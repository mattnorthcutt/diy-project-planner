<!-- Last updated: 2026-12-10 -->
<!-- Last change: Documented Identity, ownership, CSRF, and deployment topology -->

# DIY Project Planner - Technical Architecture

## System Overview
The API runs on ASP.NET Core with PostgreSQL, EF Core, and ASP.NET Core Identity. Planning endpoints run in every environment and require an authenticated caller. The health endpoint is public. Development exposes Swagger, and the PostgreSQL-backed HTTP suite runs against the production application configuration.

Docker Compose runs PostgreSQL while the API runs on the host. Apply migrations explicitly with `dotnet ef database update`. The deployment diagram shows the planned same-origin ingress and the implemented SPA, API, and database.

```mermaid
flowchart LR
    Browser["Browser and React SPA"]
    Ingress["Same-origin HTTPS ingress (planned)"]
    Assets["React production assets"]
    Api["ASP.NET Core API and Identity"]
    Db[("Private PostgreSQL")]
    Browser --> Ingress
    Ingress -->|Page and assets| Assets
    Ingress -->|/api requests and cookies| Api
    Api --> Db
```

## Component Breakdown

- **React SPA** renders authenticated project views and uses TanStack Query for server state. See the [frontend guide](FRONTEND.md) for the directory structure, HTTPS proxy, and browser verification.
- **Controllers**: handle HTTP concerns only (routing, model binding, status codes). They call into services and translate results/exceptions into `ActionResult`s; no EF Core or business logic lives here.
- **Services**: hold all business logic (ownership checks, cost aggregation, progress derivation, step reordering, resource-link parent validation). Each major entity has a corresponding service interface (`IProjectService`, `IStepService`, `IMaterialService`, `IResourceLinkService`).
- **AppDbContext (EF Core)**: the only component that talks to PostgreSQL. There is deliberately no repository layer on top of it: `DbContext` already implements the Unit of Work/Repository patterns, so an additional repository abstraction would mostly rename EF Core calls without adding real value at this project's size.
- **ICurrentUser**: a small abstraction (`string UserId { get; }`) that every service depends on instead of reading a user ID from anywhere directly. See "Authentication and Current User" below.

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
- Scoped `ProjectService` uses scoped `AppDbContext` and `ICurrentUser`. The list and detail queries use no-tracking projections. Write lookups load a tracked project using both owner and ID. Missing and foreign projects produce 404. A delete leaves child cleanup to the database cascades.
- The service supplies UTC timestamps on insert and refreshes `UpdatedAt` on PUT and PATCH. `CreatedAt` and ownership are established at creation.
- The fallback authorization policy protects planning routes. Explicitly public routes are health, CSRF bootstrap, registration, and login.

## Data Model

### Authentication and current user

`ApplicationUser` and `AppDbContext` use the existing Identity schema. Identity stores salted password hashes and normalizes handles; the unique index arbitrates concurrent duplicate registration attempts. No email, full name, or verification data is collected. Five failed passwords trigger a 15-minute account lockout. The API responds generically to failed login attempts. Registration and login share a per-instance concurrency limit to cap credential work.

`ClaimsCurrentUser` reads `ClaimTypes.NameIdentifier` from the authenticated principal. Planning services continue to depend on `ICurrentUser`. Project writes use the claim when assigning an owner, and child resources are authorized through their project. A request for another owner's resource returns 404. Existing data and the legacy passwordless account stay in the database under their original IDs.

The session is a browser-session cookie whose ticket expires after one hour on the server. It uses the `__Host-` prefix, Secure, HttpOnly, SameSite=Strict, path `/`, and no domain attribute. The API validates the Identity security stamp each time it authenticates a cookie. Logout rotates the persisted stamp before clearing the client cookie, so copied tickets and all other sessions for that account are invalidated. This trades a database lookup per authenticated request and account-wide logout for immediate revocation without a new session table.

The API issues an ASP.NET Core antiforgery cookie and returns the corresponding request token as JSON. The global authorization filter checks unsafe controller methods, including login and registration. The frontend refreshes the token after authentication state changes. The browser uses relative URLs under one HTTPS origin. That setup avoids a cross-origin credential policy and dependence on cross-site cookie support. The tradeoff is routing frontend assets and API requests through a common host. An independently hosted UI can still sit behind the common gateway.

Alternative bearer tokens would change the frontend's token storage, refresh, and revocation responsibilities. Cross-origin credentialed cookies require an explicit origin allowlist and additional browser and proxy verification. Neither is part of the current integration contract.

### Database schema

The `AddProjectPlanningSchema` migration adds four planning tables to the existing Identity schema. The migration was verified on disposable PostgreSQL 16, including catalog inspection, insert and delete behavior, rollback to `InitialIdentityCreate`, and reapplication. The verified migration was applied to the local `diyplanner` database. Both migrations are recorded in EF Core’s migration history, and all seven Identity tables retained their existing data, including the seeded development user.

#### Relationships and integrity

- Each project has one Identity owner. The required foreign key restricts user deletion while the user still owns projects. Steps and materials each have one project and cascade on project deletion.
- Each resource link belongs to one project or one step. Both foreign keys are individually nullable and `CK_ResourceLink_ExactlyOneParent` requires exactly one to be populated. Deleting either parent cascades to its links. Project deletion also reaches step links through the steps. Ownership follows the parent chain to the project's user. Project CRUD filters by owner. Child APIs enforce the same rule through the parent relationship and include every parent ID supplied by the route.
- EF navigations expose `ApplicationUser.Projects`, `Project.User`, `Project.Steps`, `Project.Materials`, `Project.ResourceLinks`, `Step.Project`, `Step.ResourceLinks`, `Material.Project`, `ResourceLink.Project`, and `ResourceLink.Step`. The project’s link collection contains direct links. Step links are available through each step.
- Identity cascades user deletion to user claims, logins, role memberships, and tokens. Role deletion cascades to role claims and memberships. The user–role join is the schema’s many-to-many relationship.
- Project indexes on `(UserId, Category)` and `(UserId, Status)` support owner-scoped filtering and owner-only lookups. The unique `(ProjectId, Position)` index also supports loading steps in order. Materials and resource links have an index on each parent FK. Identity keeps its unique normalized user and role name indexes, its nonunique normalized email index, and its existing FK indexes.

#### Schema design decisions

- Category stays free-form text. Owner-scoped name substring search is planned for the API layer, with no dedicated search index in this migration.
- Step positions must be positive and unique within a project. The service returns positions in order and translates the named uniqueness violation to HTTP 409. Positions may have gaps after a move or deletion. Contiguous bulk reordering remains a separate feature.
- Quantities are positive and monetary amounts can be zero. Numeric checks reject PostgreSQL’s `NaN` value. Costs represent line totals. SQL aggregates sum the stored amounts and exclude unknown actual costs. Purchase status and the availability of an actual cost are independent.
- Required human-entered text rejects whitespace-only values. URL syntax and scheme validation belong at the API layer.
- Timestamps use PostgreSQL `timestamp with time zone` and C# `DateTimeOffset`. Supply offset-zero values when writing explicitly. `CURRENT_TIMESTAMP` supplies insert defaults and `UpdatedAt` requires an explicit write on edits.
- Progress and project cost totals are derived from stored steps and material lines. Keys, text lengths, numeric ranges, and one-parent rules live in the database. Services filter by ownership and validate route parents. Request DTOs validate field shape, numeric precision, and URL scheme.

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
The [planning API reference](API.md) lists the implemented routes and request contracts. `GET /health` returns a static health response. Swagger UI and its OpenAPI document are available in Development.

Every planning route resolves the current user via `ICurrentUser` and every query/command in the service layer filters or checks ownership by that user's Id; a project (or its steps/materials/links) that belongs to a different user is treated as not found. Controllers accept and return DTOs, never EF entities directly, so the wire format can evolve independently of the schema.

## Infrastructure and deployment

- Compose publishes PostgreSQL on `127.0.0.1:15432` and stores the cluster on the `postgres_data` volume. The host-run API uses the ignored local environment file after exporting it, and explicitly applied migrations.
- For the planned same-origin HTTPS gateway, route `/api/*` and optionally `/health` to ASP.NET Core. Serve the SPA assets and fallback routes on the same public scheme, host, and port. Preserve request cookies, `Set-Cookie`, the CSRF header, and no-store responses. For TLS termination before Kestrel, either use HTTPS to the upstream or configure forwarded headers and explicit trusted proxies before redirect and authentication middleware. Verify HTTPS detection against the actual hosting setup.
- Connect to Neon over PostgreSQL TLS with hostname validation and a restricted runtime role. The EF Core Data Protection provider reads and appends certificate-encrypted keys in the application PostgreSQL database. The wrapping private key is stored separately in Render secrets. Container replacement preserves sessions when the database, application discriminator, and wrapping certificate remain compatible.
- The backend targets [.NET 10 LTS](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core), supported through November 14, 2028. GitHub Actions verification and hosted deployment are tracked separately.
- Account recovery, email verification, and per-device session controls are future features. The edge can add IP-aware abuse limits to complement database-backed account lockout and the per-instance credential concurrency limit.

## Key Technical Decisions
- **Controllers + service layer, no repository layer**: `DbContext` already is a Unit of Work/Repository; a separate repository layer would add ceremony without value at this project's size.
- **Identity-compatible ownership** keeps the existing user foreign key and scopes all planning queries using the authenticated subject.
- **Mixed primary key strategy**: `string` (Identity's default) for `ApplicationUser`, `int` for every other entity. Only the identity type needs to anticipate the auth phase.
- **Resource link parent validation** uses a database check constraint. The API assigns a single parent from the route and rejects parent IDs in request bodies.
- **Step position uniqueness** is enforced by the database. The service returns 409 when a requested position is occupied.
- **Integration tests use a real, disposable PostgreSQL database**: InMemory doesn't enforce relational integrity (check constraints, cascades, unique indexes), which would let real bugs pass silently.
- **Same-origin ingress** lets separately built React assets and the API share one browser origin. The [production runbook](PRODUCTION.md) specifies the Render HTTPS edge, the PostgreSQL TLS connection, and persistent Data Protection key storage.

## Project Conventions

### Development Philosophy
Keep controllers thin; all business logic lives in services. Do not introduce a repository layer over EF Core. Prefer the simplest structure that satisfies the current requirements; do not add abstractions (e.g., CQRS, MediatR, generic repositories) speculatively.

### Testing
- **HTTP tests** verify that health is public, anonymous planning calls return 401, and legacy identity headers have no effect in Development or Production.
- **PostgreSQL integration tests** run the production application pipeline through `WebApplicationFactory`. The fixture registers users through the API and uses real cookies and CSRF tokens. Set `DIYPLANNER_TEST_POSTGRES` to a disposable PostgreSQL server connection with permission to create and drop databases. The fixture generates a unique database name, applies migrations, and drops the database at teardown. Without the variable, database tests report skips.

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
