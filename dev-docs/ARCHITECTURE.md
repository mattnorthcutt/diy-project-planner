<!-- Last updated: 2026-12-09 -->
<!-- Last change: Documented Project CRUD and its PostgreSQL-backed tests -->

# DIY Project Planner - Technical Architecture

## System Overview
The implemented system is a .NET 8 ASP.NET Core API with `GET /health`, Development Swagger, PostgreSQL via EF Core/Npgsql, and the Identity and planning schemas applied to the local development database. Identity Core services use EF stores. In Development only, startup seeds a passwordless user and scoped `ICurrentUser` resolves that user's fixed ID. Registration, login, and authentication middleware are not implemented. Project CRUD is available in Development. Unit tests cover the current-user contract and the HTTP suite exercises Project behavior with a disposable PostgreSQL database.

Docker Compose currently runs PostgreSQL only; the API runs on the host. Migrations are applied explicitly with `dotnet ef database update`, not automatically on startup. Frontend, CI, deployment, and the Step, Material, and ResourceLink APIs are planned.

The diagram and component descriptions below describe the target architecture: a React SPA calling thin controllers and entity services backed by PostgreSQL, with no repository layer. API containerization, Render hosting, and GitHub Actions remain planned.

```mermaid
graph TD
    subgraph Client
        A[React SPA]
    end

    subgraph API["ASP.NET Core Web API"]
        B1[Controllers]
        B2[Services]
        B3[AppDbContext - EF Core]
        B1 --> B2 --> B3
    end

    DB[(PostgreSQL)]
    A -->|HTTPS / JSON| B1
    B3 --> DB

    subgraph CI/CD
        GH[GitHub Actions: build + xUnit tests]
    end

    subgraph Render
        RA[Web Service: API]
        RF[Static Site: Frontend]
        RD[(Managed PostgreSQL)]
    end

    GH -->|status checks gate merge to main| GH2[main branch]
    GH2 -->|auto-deploy on push| RA
    GH2 -->|auto-deploy on push| RF
    RA --> RD
```

## Component Breakdown

- **React SPA**: renders the project list/detail views, calls the API, has no server-side rendering or business logic of its own. The roadmap specifies Vite for the planned scaffold.
- **Controllers**: handle HTTP concerns only (routing, model binding, status codes). They call into services and translate results/exceptions into `ActionResult`s; no EF Core or business logic lives here.
- **Services**: hold all business logic (ownership checks, cost aggregation, progress derivation, step reordering, resource-link parent validation). Each major entity has a corresponding service interface (`IProjectService`, `IStepService`, `IMaterialService`, `IResourceLinkService`).
- **AppDbContext (EF Core)**: the only component that talks to PostgreSQL. There is deliberately no repository layer on top of it: `DbContext` already implements the Unit of Work/Repository patterns, so an additional repository abstraction would mostly rename EF Core calls without adding real value at this project's size.
- **ICurrentUser**: a small abstraction (`string UserId { get; }`) that every service depends on instead of reading a user ID from anywhere directly. See "Current User & Future Authentication" below.

## Project API

| Method and route | Successful response |
| --- | --- |
| GET `/api/projects` | 200 with list DTOs, or an empty array |
| GET `/api/projects/{id}` | 200 with a detail DTO |
| POST `/api/projects` | 201 with a detail DTO and Location header |
| PUT `/api/projects/{id}` | 200 with the replaced detail DTO |
| PATCH `/api/projects/{id}/status` | 200 with the updated detail DTO |
| DELETE `/api/projects/{id}` | 204 with an empty body |

- List filters use optional status and exact category equality after trimming the query category. Filtering composes with ownership and orders by `CreatedAt DESC, Id DESC`. JSON statuses are integers from 0 through 3. The query also accepts enum names.
- `[ApiController]` returns 400 for invalid inputs. Requests validate required text, length and status. The JSON write DTOs reject unknown properties, including ownership and timestamps. Creation defaults to `NotStarted`; PUT requires all required fields and clears description when omitted or null. PATCH takes only status.
- In Development, scoped `ProjectService` uses scoped `AppDbContext` and `ICurrentUser`. The list and detail queries use no-tracking projections. Write lookups load a tracked project using both owner and ID. Missing and foreign projects produce 404. A delete leaves child cleanup to the database cascades.
- The service supplies UTC timestamps on insert and refreshes `UpdatedAt` on PUT and PATCH. `CreatedAt` and ownership are established at creation.
- Project routes are suppressed outside Development until authenticated caller resolution is implemented. The existing Development-only checks in both the seeded current-user service and the seeder still apply.

## Data Model

### Current User & Future Authentication
`ApplicationUser : IdentityUser` is defined now, and `AppDbContext : IdentityDbContext<ApplicationUser>` from the start, even though registration, login, authentication middleware, and the user-facing auth flow are deferred to a later phase. In Development only, one passwordless `ApplicationUser` row is seeded at startup with a fixed, well-known Id using `UserManager`. Existing rows with that Id are preserved. `ICurrentUser` and the seeder are registered only in Development, and both implementations reject other environments. Production has no seeded-user fallback; authenticated user resolution remains a later phase. The following examples illustrate the current-user contract:

```csharp
public interface ICurrentUser
{
    string UserId { get; }
}

// MVP implementation: always returns the seeded user's Id.
public class SeededCurrentUser : ICurrentUser
{
    public string UserId => SeedData.DefaultUserId; // a fixed, well-known GUID string
}

// Later (auth phase): registered via DI once auth middleware/config is in place.
public class HttpContextCurrentUser : ICurrentUser
{
    public string UserId => _httpContextAccessor.HttpContext!.User
        .FindFirstValue(ClaimTypes.NameIdentifier)!;
}
```

Controllers and services depend only on `ICurrentUser`, never on a literal ID or on `HttpContext` directly, so the service-layer ownership logic itself does not need to change when the auth phase begins. Swapping the DI registration from `SeededCurrentUser` to `HttpContextCurrentUser` in `Program.cs` is how the current user is resolved post-auth, but it is not the only change the auth phase requires: that phase also adds ASP.NET Core Identity configuration, authentication/authorization middleware, registration/login endpoints and UI, and the `HttpContextCurrentUser` implementation itself.

**Trade-off**: adopting the Identity schema (`AspNetUsers` and friends) now means the `Users` table carries several columns (`PasswordHash`, `SecurityStamp`, `PhoneNumber`, lockout fields, etc.) that are unused until the auth phase. That cost is accepted deliberately to avoid a schema rework and a rewrite of every `UserId` foreign key and ownership query when Identity is wired up later, since `ApplicationUser.Id` (a `string`, Identity's default key type) is the type that `Project.UserId` references. Primary keys are otherwise kept as `int` for `Project`, `Step`, `Material`, and `ResourceLink`, since only the user identity needs to anticipate Identity's key type.

### Database schema

The `AddProjectPlanningSchema` migration adds four planning tables to the existing Identity schema. The migration was verified on disposable PostgreSQL 16, including catalog inspection, insert and delete behavior, rollback to `InitialIdentityCreate`, and reapplication. The verified migration was applied to the local `diyplanner` database. Both migrations are recorded in EF Core’s migration history, and all seven Identity tables retained their existing data, including the seeded development user.

#### Relationships and integrity

- Each project has one Identity owner. The required foreign key restricts user deletion while the user still owns projects. Steps and materials each have one project and cascade on project deletion.
- Each resource link belongs to one project or one step. Both foreign keys are individually nullable and `CK_ResourceLink_ExactlyOneParent` requires exactly one to be populated. Deleting either parent cascades to its links. Project deletion also reaches step links through the steps. Ownership follows the parent chain to the project's user. Project CRUD checks ownership in its query. The child APIs will use the parent relationship to enforce the same rule.
- EF navigations expose `ApplicationUser.Projects`, `Project.User`, `Project.Steps`, `Project.Materials`, `Project.ResourceLinks`, `Step.Project`, `Step.ResourceLinks`, `Material.Project`, `ResourceLink.Project`, and `ResourceLink.Step`. The project’s link collection contains direct links. Step links are available through each step.
- Identity cascades user deletion to user claims, logins, role memberships, and tokens. Role deletion cascades to role claims and memberships. The user–role join is the schema’s many-to-many relationship.
- Project indexes on `(UserId, Category)` and `(UserId, Status)` support owner-scoped filtering and owner-only lookups. The unique `(ProjectId, Position)` index also supports loading steps in order. Materials and resource links have an index on each parent FK. Identity keeps its unique normalized user and role name indexes, its nonunique normalized email index, and its existing FK indexes.

#### Schema design decisions

- Category stays free-form text. Owner-scoped name substring search is planned for the API layer, with no dedicated search index in this migration.
- Step positions must be positive and unique within a project. The future service will keep them contiguous and reorder them transactionally using collision-free intermediate positions because PostgreSQL checks the unique index during updates.
- Quantities are positive and monetary amounts can be zero. Numeric checks reject PostgreSQL’s `NaN` value. Costs represent line totals and future project aggregates will sum these amounts, excluding unknown actual costs. Purchase status and the availability of an actual cost are independent.
- Required human-entered text rejects whitespace-only values. URL syntax and scheme validation belong at the API layer.
- Timestamps use PostgreSQL `timestamp with time zone` and C# `DateTimeOffset`. Supply offset-zero values when writing explicitly. `CURRENT_TIMESTAMP` supplies insert defaults and `UpdatedAt` requires an explicit write on edits.
- Progress and project cost totals will be derived from stored steps and material lines. Keys, text lengths, numeric ranges, and one-parent rules live in the database. Ownership filtering, URL validation, aggregation, and reorder behavior belong to the planned services.

#### Table and column reference

Types below are C# equivalents. A trailing `?` indicates a nullable column. All other fields are required in the database, including fields populated by defaults.

##### `Projects`

Stores a plan owned by one Identity account.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `int` | Generated primary key |
| `UserId` | `string` | Required foreign key to AspNetUsers.Id |
| `Name` | `string` | Required nonblank project name, maximum 200 characters |
| `Description` | `string?` | Optional project notes, maximum 4,000 characters |
| `Category` | `string` | Required nonblank category, maximum 100 characters |
| `Status` | `ProjectStatus` | Lifecycle status stored as an integer. NotStarted = 0 (default), InProgress = 1, OnHold = 2, Completed = 3 |
| `CreatedAt` | `DateTimeOffset` | Creation instant, defaults to the insert transaction timestamp |
| `UpdatedAt` | `DateTimeOffset` | Last edit instant, initialized on insert and set explicitly by future writers |

##### `Steps`

Stores a task and its place in a project’s sequence.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `int` | Generated primary key |
| `ProjectId` | `int` | Required foreign key to Projects.Id |
| `Position` | `int` | Positive one-based position, unique within the project |
| `Title` | `string` | Required nonblank task title, maximum 200 characters |
| `Description` | `string?` | Optional instructions, maximum 4,000 characters |
| `IsCompleted` | `bool` | Completion flag, defaults to false |
| `CreatedAt` | `DateTimeOffset` | Creation instant, defaults to the insert transaction timestamp |

##### `Materials`

Stores one material line for a project and tracks its cost and purchase status.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `int` | Generated primary key |
| `ProjectId` | `int` | Required foreign key to Projects.Id |
| `Name` | `string` | Required nonblank material name, maximum 200 characters |
| `Quantity` | `decimal` | Positive quantity, including fractional amounts, numeric(10,2) |
| `EstimatedCost` | `decimal` | Nonnegative estimated cost for the line, numeric(12,2) |
| `ActualCost` | `decimal?` | Nonnegative actual cost for the line, numeric(12,2). Null represents an unknown cost |
| `IsPurchased` | `bool` | Purchase flag, defaults to false |

##### `ResourceLinks`

Stores a labeled external resource at project or step level.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `int` | Generated primary key |
| `ProjectId` | `int?` | Foreign key to Projects.Id for a project-level link |
| `StepId` | `int?` | Foreign key to Steps.Id for a step-level link |
| `Label` | `string` | Required nonblank display text, maximum 200 characters |
| `Url` | `string` | Required nonblank destination, maximum 2,048 characters |

##### `AspNetUsers`

Stores Identity accounts and serves as the ownership root for projects.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `string` | Primary key and project owner identifier |
| `UserName` | `string?` | Account name, maximum 256 characters |
| `NormalizedUserName` | `string?` | Indexed canonical account name, maximum 256 characters |
| `Email` | `string?` | Account email address, maximum 256 characters |
| `NormalizedEmail` | `string?` | Indexed canonical email address, maximum 256 characters |
| `EmailConfirmed` | `bool` | Whether the email address was verified |
| `PasswordHash` | `string?` | Password credential hash |
| `SecurityStamp` | `string?` | Credential change marker |
| `ConcurrencyStamp` | `string?` | Optimistic concurrency marker |
| `PhoneNumber` | `string?` | Account phone number |
| `PhoneNumberConfirmed` | `bool` | Whether the phone number was verified |
| `TwoFactorEnabled` | `bool` | Whether two-factor authentication is enabled |
| `LockoutEnd` | `DateTimeOffset?` | Lockout expiration instant |
| `LockoutEnabled` | `bool` | Whether the account can be locked out |
| `AccessFailedCount` | `int` | Failed sign-in counter |

##### `AspNetRoles`

Stores Identity role definitions.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `string` | Primary key |
| `Name` | `string?` | Role name, maximum 256 characters |
| `NormalizedName` | `string?` | Indexed canonical role name, maximum 256 characters |
| `ConcurrencyStamp` | `string?` | Optimistic concurrency marker |

##### `AspNetRoleClaims`

Stores claim values associated with roles.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `int` | Generated primary key |
| `RoleId` | `string` | Required foreign key to AspNetRoles.Id |
| `ClaimType` | `string?` | Claim kind |
| `ClaimValue` | `string?` | Claim payload |

##### `AspNetUserClaims`

Stores claim values associated with individual accounts.

| Property | Type | Purpose |
| --- | --- | --- |
| `Id` | `int` | Generated primary key |
| `UserId` | `string` | Required foreign key to AspNetUsers.Id |
| `ClaimType` | `string?` | Claim kind |
| `ClaimValue` | `string?` | Claim payload |

##### `AspNetUserLogins`

Associates external-provider identities with local accounts.

| Property | Type | Purpose |
| --- | --- | --- |
| `LoginProvider` | `string` | Provider identifier, composite primary key component |
| `ProviderKey` | `string` | External account identifier, composite primary key component |
| `ProviderDisplayName` | `string?` | Human-readable provider name |
| `UserId` | `string` | Required foreign key to AspNetUsers.Id |

##### `AspNetUserRoles`

Joins accounts and roles in a many-to-many relationship.

| Property | Type | Purpose |
| --- | --- | --- |
| `UserId` | `string` | Foreign key to AspNetUsers.Id and composite primary key component |
| `RoleId` | `string` | Foreign key to AspNetRoles.Id and composite primary key component |

##### `AspNetUserTokens`

Stores Identity token values by account, provider, and token name.

| Property | Type | Purpose |
| --- | --- | --- |
| `UserId` | `string` | Foreign key to AspNetUsers.Id and composite primary key component |
| `LoginProvider` | `string` | Token provider, composite primary key component |
| `Name` | `string` | Token name, composite primary key component |
| `Value` | `string?` | Stored token value |

##### `__EFMigrationsHistory`

Records applied EF Core migrations. It is managed by EF Core and has no domain relationships.

| Property | Type | Purpose |
| --- | --- | --- |
| `MigrationId` | `string` | Primary key, maximum 150 characters |
| `ProductVersion` | `string` | EF Core version recorded with the migration, maximum 32 characters |

#### Entity relationship diagram

Each resource-link relationship is optional on its own. The exactly-one check applies across both.

```mermaid
erDiagram
    AspNetUsers ||..o{ Projects : owns
    Projects ||..o{ Steps : contains
    Projects ||..o{ Materials : contains
    Projects |o..o{ ResourceLinks : "has direct links"
    Steps |o..o{ ResourceLinks : "has step links"
    AspNetRoles ||..o{ AspNetRoleClaims : has
    AspNetUsers ||..o{ AspNetUserClaims : has
    AspNetUsers ||..o{ AspNetUserLogins : has
    AspNetUsers ||--o{ AspNetUserRoles : joins
    AspNetRoles ||--o{ AspNetUserRoles : joins
    AspNetUsers ||--o{ AspNetUserTokens : has

    Projects {
        int Id PK
        string UserId FK
        string Name
        string Description "nullable"
        string Category
        ProjectStatus Status
        DateTimeOffset CreatedAt
        DateTimeOffset UpdatedAt
    }
    Steps {
        int Id PK
        int ProjectId FK
        int Position
        string Title
        string Description "nullable"
        bool IsCompleted
        DateTimeOffset CreatedAt
    }
    Materials {
        int Id PK
        int ProjectId FK
        string Name
        decimal Quantity
        decimal EstimatedCost
        decimal ActualCost "nullable"
        bool IsPurchased
    }
    ResourceLinks {
        int Id PK
        int ProjectId FK "nullable"
        int StepId FK "nullable"
        string Label
        string Url
    }
    AspNetUsers {
        string Id PK
        string UserName "nullable"
        string NormalizedUserName "nullable"
        string Email "nullable"
        string NormalizedEmail "nullable"
        bool EmailConfirmed
        string PasswordHash "nullable"
        string SecurityStamp "nullable"
        string ConcurrencyStamp "nullable"
        string PhoneNumber "nullable"
        bool PhoneNumberConfirmed
        bool TwoFactorEnabled
        DateTimeOffset LockoutEnd "nullable"
        bool LockoutEnabled
        int AccessFailedCount
    }
    AspNetRoles {
        string Id PK
        string Name "nullable"
        string NormalizedName "nullable"
        string ConcurrencyStamp "nullable"
    }
    AspNetRoleClaims {
        int Id PK
        string RoleId FK
        string ClaimType "nullable"
        string ClaimValue "nullable"
    }
    AspNetUserClaims {
        int Id PK
        string UserId FK
        string ClaimType "nullable"
        string ClaimValue "nullable"
    }
    AspNetUserLogins {
        string LoginProvider PK
        string ProviderKey PK
        string ProviderDisplayName "nullable"
        string UserId FK
    }
    AspNetUserRoles {
        string UserId PK, FK
        string RoleId PK, FK
    }
    AspNetUserTokens {
        string UserId PK, FK
        string LoginProvider PK
        string Name PK
        string Value "nullable"
    }
    __EFMigrationsHistory {
        string MigrationId PK
        string ProductVersion
    }
```

## API Design
The implemented application endpoint is `GET /health`, returning a static healthy response; it does not check the database. Swagger UI and its OpenAPI document are available in Development. All resource routes below are planned.

REST-ish resource routes, nested under the owning project where that reflects the data model:

- `GET /api/projects?search=&category=&status=` — list the current user's projects, filterable by name search, category, and status.
- `GET /api/projects/{id}`, `POST /api/projects`, `PUT /api/projects/{id}`, `DELETE /api/projects/{id}`
- `GET/POST /api/projects/{projectId}/steps`, `PUT/DELETE /api/projects/{projectId}/steps/{stepId}`
- `GET/POST /api/projects/{projectId}/materials`, `PUT/DELETE /api/projects/{projectId}/materials/{materialId}`
- `GET/POST /api/projects/{projectId}/links` (project-level resource links)
- `GET/POST /api/projects/{projectId}/steps/{stepId}/links` (step-level resource links)
- `PUT/DELETE /api/links/{linkId}` (shared update/delete path, since a link's parent doesn't change)

Every route resolves the current user via `ICurrentUser` and every query/command in the service layer filters or checks ownership by that user's Id; a project (or its steps/materials/links) that belongs to a different user is treated as not found. Controllers accept and return DTOs, never EF entities directly, so the wire format can evolve independently of the schema.

There is no authentication middleware yet. In Development, services that resolve `ICurrentUser` receive the seeded user ID; the health endpoint does not resolve a user. No `ICurrentUser` is registered outside Development. The `ICurrentUser` resolution is intentionally the only thing that changes *within the service and controller layer* when the auth phase begins; the auth phase as a whole also adds Identity configuration, middleware, and endpoints/UI (see "Current User & Future Authentication" above).

## Infrastructure & Deployment

**Local development (implemented)**: root `docker-compose.yml` runs PostgreSQL 16 with persistent storage. The API runs separately on the host. Its connection string is supplied through the process environment; ASP.NET Core does not automatically load `.env`. Migrations are applied manually before starting the API in Development, where user seeding requires the Identity schema.

**Local development (planned)**: add an API Dockerfile and extend Compose to run the API alongside PostgreSQL. The planned React/Vite frontend uses its own development server. Automatic Development migration application is part of the original target design and has not been implemented.

**Production (Render, planned)**:
- API: Render Web Service built from a future `backend/DiyPlanner.Api/Dockerfile`.
- Frontend: Render Static Site built from the future frontend production output.
- Database: Render managed PostgreSQL.
- The target design applies migrations automatically on startup, a simplification for a single-instance, low-traffic portfolio deployment. This behavior is not implemented.
- Connection strings and `ASPNETCORE_ENVIRONMENT=Production` will be supplied through deployment environment variables, not committed files. Development user seeding and current-user resolution are disabled outside Development.

**CI/CD (planned)**: GitHub Actions will restore, build, and run the xUnit suite, including the PostgreSQL integration tests with a disposable database server. Render auto-deployment from `main` and CI merge gating are not configured yet.

## Key Technical Decisions
- **Controllers + service layer, no repository layer**: `DbContext` already is a Unit of Work/Repository; a separate repository layer would add ceremony without value at this project's size.
- **`ApplicationUser : IdentityUser` and Identity-compatible schema from day one**, with a seeded default user resolved through `ICurrentUser`: accepts unused Identity columns pre-auth in exchange for no `UserId`-type rework and no hard-coded user IDs anywhere in business logic.
- **Mixed primary key strategy**: `string` (Identity's default) for `ApplicationUser`, `int` for every other entity. Only the identity type needs to anticipate the auth phase.
- **Resource link parent validation** uses a database check constraint. Planned service validation will translate invalid input into a clear client error.
- **Step position uniqueness** is enforced by the database. The planned service will keep positions contiguous.
- **Integration tests use a real, disposable PostgreSQL database**: InMemory doesn't enforce relational integrity (check constraints, cascades, unique indexes), which would let real bugs pass silently.
- **Render for hosting**: matches this project's complexity, a Dockerized API, a static frontend, and managed Postgres, all deployed from one GitHub-connected dashboard, appropriate for a solo, low-traffic portfolio app.

## Project Conventions

### Development Philosophy
Keep controllers thin; all business logic lives in services. Do not introduce a repository layer over EF Core. Prefer the simplest structure that satisfies the current requirements; do not add abstractions (e.g., CQRS, MediatR, generic repositories) speculatively.

### Testing
- **Unit tests (xUnit)**: pure business rules and calculations that don't need a database, e.g., cost aggregation (estimated/actual totals), progress derivation (completed vs. total steps), `ResourceLink` parent validation logic, step-position reordering logic.
- **Integration tests (xUnit + `WebApplicationFactory` + PostgreSQL)** exercise real HTTP requests through the app pipeline and EF Core. Set `DIYPLANNER_TEST_POSTGRES` to a disposable PostgreSQL server connection string with permission to create and drop databases. The fixture replaces the database name with a generated one, applies the real migrations, and drops the generated database at teardown. It substitutes a test-only `ICurrentUser` and creates separate Identity users to exercise ownership. Without the variable, PostgreSQL tests report skips. The production route test and current-user unit tests run without PostgreSQL.

To run the full suite with a local disposable PostgreSQL 16 instance:

```bash
docker run --rm -d --name diyplanner-crud-postgres -e POSTGRES_HOST_AUTH_METHOD=trust -p 127.0.0.1:55432:5432 postgres:16
docker exec diyplanner-crud-postgres pg_isready -U postgres
DIYPLANNER_TEST_POSTGRES='Host=127.0.0.1;Port=55432;Username=postgres' dotnet test DiyPlanner.sln -m:1
docker stop diyplanner-crud-postgres
```


### Code Style
Nullable reference types enabled. Async all the way down (`Async` suffix on service/controller methods). DTOs are distinct types from EF entities; controllers never accept or return entities directly. Standard C# naming: PascalCase for public members and types, camelCase for locals and parameters.

### Error Handling
Use ASP.NET Core's `ProblemDetails` for error responses, produced by a centralized exception-handling middleware rather than try/catch blocks scattered through controllers. Log via `ILogger<T>`; never swallow an exception silently.

### Commits & PRs
Conventional Commits style (`feat:`, `fix:`, `chore:`, `test:`, etc.), matching the learning goal of building good habits around commit hygiene.

### AI Rules
- Do not introduce a repository layer over EF Core, or reintroduce a hard-coded user ID, without raising it for discussion first; both are deliberate decisions recorded above.
- Any change to a service's business logic should come with a corresponding xUnit test (unit or integration, per the split above).
