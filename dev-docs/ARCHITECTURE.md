<!-- Last updated: 2026-10-30 -->
<!-- Last change: Distinguished implemented foundation from planned architecture and deployment -->

# DIY Project Planner - Technical Architecture

## System Overview
The implemented system is a .NET 8 ASP.NET Core API with `GET /health`, Development Swagger, PostgreSQL via EF Core/Npgsql, and the applied initial Identity schema. Identity Core services use EF stores. In Development only, startup seeds a passwordless user and scoped `ICurrentUser` resolves that user's fixed ID. Registration, login, and authentication middleware are not implemented. Six unit tests cover the current-user contract and environment guards; database integration tests remain planned.

Docker Compose currently runs PostgreSQL only; the API runs on the host. Migrations are applied explicitly with `dotnet ef database update`, not automatically on startup. There is no frontend, project CRUD, CI workflow, or deployment yet.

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

**Trade-off**: adopting the Identity schema (`AspNetUsers` and friends) now means the `Users` table carries several columns (`PasswordHash`, `SecurityStamp`, `PhoneNumber`, lockout fields, etc.) that are unused until the auth phase. That cost is accepted deliberately to avoid a schema rework and a rewrite of every `UserId` foreign key and ownership query when Identity is wired up later, since `ApplicationUser.Id` (a `string`, Identity's default key type) is the same type `Project.UserId` will reference then. Primary keys are otherwise kept as `int` for `Project`, `Step`, `Material`, and `ResourceLink`, since only the user identity needs to anticipate Identity's key type.

### Schema
Only the Identity schema is implemented. `Project`, `Step`, `Material`, `ResourceLink`, and their constraints below are planned.

- **ApplicationUser** (`AspNetUsers`, via `IdentityUser`): `Id` (string, PK), `Email`, `UserName`, plus the standard Identity columns (unused pre-auth).
- **Project**: `Id` (int, PK), `UserId` (string, FK -> ApplicationUser), `Name`, `Description`, `Category`, `Status` (enum: NotStarted, InProgress, OnHold, Completed), `CreatedAt`, `UpdatedAt`.
- **Step**: `Id` (int, PK), `ProjectId` (int, FK -> Project), `Position` (int, defines step order), `Title`, `Description`, `IsCompleted` (bool), `CreatedAt`.
- **Material**: `Id` (int, PK), `ProjectId` (int, FK -> Project), `Name`, `Quantity` (decimal), `EstimatedCost` (decimal), `ActualCost` (decimal, nullable: unknown-yet is not the same as $0), `IsPurchased` (bool).
- **ResourceLink**: `Id` (int, PK), `ProjectId` (int, FK -> Project, nullable), `StepId` (int, FK -> Step, nullable), `Label`, `Url`. Exactly one of `ProjectId`/`StepId` must be set, never both, never neither.

Monetary and quantity columns use explicit PostgreSQL precision rather than `decimal`'s C# default, configured via EF Core's Fluent API:
```csharp
builder.Property(m => m.EstimatedCost).HasColumnType("numeric(12,2)");
builder.Property(m => m.ActualCost).HasColumnType("numeric(12,2)");
builder.Property(m => m.Quantity).HasColumnType("numeric(10,2)");
```

The `ResourceLink` exactly-one-parent invariant is enforced twice: in the service layer (validated before every insert/update, so the API returns a clean 400 rather than a database error) and as a PostgreSQL check constraint (so the invariant holds even against a bug or direct database access):
```csharp
modelBuilder.Entity<ResourceLink>().ToTable(t => t.HasCheckConstraint(
    "CK_ResourceLink_ExactlyOneParent",
    "(\"ProjectId\" IS NOT NULL AND \"StepId\" IS NULL) OR (\"ProjectId\" IS NULL AND \"StepId\" IS NOT NULL)"));
```

`Step.Position` is unique within a project, enforced by a database-level composite unique index in addition to the reordering logic in `IStepService`:
```csharp
modelBuilder.Entity<Step>()
    .HasIndex(s => new { s.ProjectId, s.Position })
    .IsUnique();
```
The step-reordering service must preserve this invariant on every insert, delete, and reorder operation (e.g., by shifting affected positions within a single transaction so no intermediate state collides), and integration tests should verify that the unique constraint holds after reordering operations.

```mermaid
erDiagram
    APPLICATION_USER ||--o{ PROJECT : owns
    PROJECT ||--o{ STEP : contains
    PROJECT ||--o{ MATERIAL : contains
    PROJECT ||--o{ RESOURCE_LINK : "has (project-level)"
    STEP ||--o{ RESOURCE_LINK : "has (step-level)"

    APPLICATION_USER {
        string Id PK "Identity default key type"
        string Email
        string UserName
        string PasswordHash "unused until auth phase"
    }
    PROJECT {
        int Id PK
        string UserId FK
        string Name
        string Description
        string Category
        string Status
        datetime CreatedAt
        datetime UpdatedAt
    }
    STEP {
        int Id PK
        int ProjectId FK
        int Position
        string Title
        string Description
        bool IsCompleted
        datetime CreatedAt
    }
    MATERIAL {
        int Id PK
        int ProjectId FK
        string Name
        decimal Quantity
        decimal EstimatedCost
        decimal ActualCost "nullable"
        bool IsPurchased
    }
    RESOURCE_LINK {
        int Id PK
        int ProjectId FK "nullable, exactly one of ProjectId/StepId"
        int StepId FK "nullable, exactly one of ProjectId/StepId"
        string Label
        string Url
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

**CI/CD (planned)**: GitHub Actions will restore, build, and run the xUnit suite, including planned PostgreSQL integration tests using Testcontainers. Render auto-deployment from `main` and CI merge gating are not configured yet.

## Key Technical Decisions
- **Controllers + service layer, no repository layer**: `DbContext` already is a Unit of Work/Repository; a separate repository layer would add ceremony without value at this project's size.
- **`ApplicationUser : IdentityUser` and Identity-compatible schema from day one**, with a seeded default user resolved through `ICurrentUser`: accepts unused Identity columns pre-auth in exchange for no `UserId`-type rework and no hard-coded user IDs anywhere in business logic.
- **Mixed primary key strategy**: `string` (Identity's default) for `ApplicationUser`, `int` for every other entity. Only the identity type needs to anticipate the auth phase.
- **`ResourceLink`'s exactly-one-parent rule is enforced twice** (service layer and DB check constraint): defense in depth against both application bugs and direct database access.
- **`Step.Position` uniqueness within a project is enforced twice** (the reordering logic in `IStepService` and a DB composite unique index on `(ProjectId, Position)`): the service keeps positions contiguous and valid during normal operation, while the database constraint guarantees the invariant even if a bug or a direct database write would otherwise violate it.
- **Integration tests use a real, disposable PostgreSQL (Testcontainers) instead of EF Core's InMemory provider**: InMemory doesn't enforce relational integrity (check constraints, cascades, unique indexes), which would let real bugs pass silently.
- **Render for hosting**: matches this project's complexity, a Dockerized API, a static frontend, and managed Postgres, all deployed from one GitHub-connected dashboard, appropriate for a solo, low-traffic portfolio app.

## Project Conventions

### Development Philosophy
Keep controllers thin; all business logic lives in services. Do not introduce a repository layer over EF Core. Prefer the simplest structure that satisfies the current requirements; do not add abstractions (e.g., CQRS, MediatR, generic repositories) speculatively.

### Testing
- **Unit tests (xUnit)**: pure business rules and calculations that don't need a database, e.g., cost aggregation (estimated/actual totals), progress derivation (completed vs. total steps), `ResourceLink` parent validation logic, step-position reordering logic.
- **Integration tests (xUnit + `WebApplicationFactory` + Testcontainers for PostgreSQL)**: anything that touches EF Core or the database, e.g., ownership filtering, the `ResourceLink` check constraint, the `Step (ProjectId, Position)` unique constraint under reordering, cascade delete behavior, and the key API request/response paths (search/filter query handling, create/update/delete flows). A real disposable Postgres instance is used deliberately instead of the EF Core InMemory provider, since InMemory silently ignores relational constraints this project relies on.

### Code Style
Nullable reference types enabled. Async all the way down (`Async` suffix on service/controller methods). DTOs are distinct types from EF entities; controllers never accept or return entities directly. Standard C# naming: PascalCase for public members and types, camelCase for locals and parameters.

### Error Handling
Use ASP.NET Core's `ProblemDetails` for error responses, produced by a centralized exception-handling middleware rather than try/catch blocks scattered through controllers. Log via `ILogger<T>`; never swallow an exception silently.

### Commits & PRs
Conventional Commits style (`feat:`, `fix:`, `chore:`, `test:`, etc.), matching the learning goal of building good habits around commit hygiene.

### AI Rules
- Do not introduce a repository layer over EF Core, or reintroduce a hard-coded user ID, without raising it for discussion first; both are deliberate decisions recorded above.
- Any change to a service's business logic should come with a corresponding xUnit test (unit or integration, per the split above).
