# DIY Project Planner

A work-in-progress full-stack application for organizing hands-on projects, from home repairs and car maintenance to PC builds and crafts. The goal is to keep project steps, materials, costs, and useful resources together so it is easy to resume work after a break.

## The problem

DIY plans often end up scattered across notes, shopping lists, browser tabs, and memory. DIY Project Planner aims to provide one place to see what is finished, what comes next, what still needs purchasing, and how costs compare with the original estimate.

## Current features

- ASP.NET Core Web API skeleton with `GET /health` and Development Swagger UI.
- PostgreSQL 16 through Docker Compose with persistent storage.
- EF Core and Npgsql configuration using an environment-supplied connection string.
- Initial migration for all seven ASP.NET Core Identity tables.
- Identity Core services backed by EF stores.
- Development-only, passwordless seeded user and scoped `ICurrentUser` abstraction.
- Environment guards that prevent seeded-user behavior outside Development.
- Six xUnit tests covering current-user resolution and environment guards.

The initial migration has been applied and seeding verified in the existing local development database. A fresh clone requires the setup below.

## Planned features

- Project creation, editing, deletion, search, and category/status filters.
- Ordered steps, completion tracking, and derived progress.
- Materials, purchase tracking, and estimated versus actual costs.
- Project-level and step-level resource links.
- React frontend, with Vite scaffolding scheduled in the roadmap.
- Registration, login, authenticated user resolution, and ownership enforcement.
- Database integration tests, GitHub Actions CI, API containerization, and Render deployment.

There are no AI features implemented or specified in the current roadmap. Authentication and the complete planning workflow are not available yet.

## Technology stack

| Area | Technology | Status |
| --- | --- | --- |
| Backend | C#, .NET 8, ASP.NET Core Web API | Implemented foundation |
| Persistence | EF Core 8.0.31, Npgsql provider 8.0.11 | Configured |
| Database | PostgreSQL 16, Docker Compose | Local development |
| Identity | ASP.NET Core Identity | Schema/services implemented; login planned |
| Tests | xUnit | Six unit tests |
| Frontend | React and Vite | Planned |
| Delivery | GitHub Actions and Render | Planned |

## Repository structure

```text
DIY Project Planner/
├── .config/dotnet-tools.json       # Pinned local EF Core CLI
├── backend/
│   ├── DiyPlanner.Api/
│   │   ├── Controllers/           # Health endpoint
│   │   ├── Data/                  # AppDbContext and development seeder
│   │   ├── Migrations/            # Identity migration and model snapshot
│   │   ├── Models/                # ApplicationUser
│   │   ├── Services/              # ICurrentUser and SeededCurrentUser
│   │   └── Program.cs             # Service registration and startup
│   └── DiyPlanner.Api.Tests/       # Unit tests
├── dev-docs/                      # Requirements, architecture, roadmap
├── .env.example                   # Example local settings only
├── DiyPlanner.sln
└── docker-compose.yml             # PostgreSQL service
```

## Architecture overview

The API connects to PostgreSQL through `AppDbContext`, which inherits from `IdentityDbContext<ApplicationUser>`. Identity Core uses EF stores. Development startup creates a user with a fixed ID if it does not already exist; `ICurrentUser` exposes that ID to future application services without duplicating it in business logic.

Seeding and the seeded current-user service are registered only in Development and also reject other environments. The seeded user has no password. Production has no seeded-user fallback, and login/authentication middleware remain deferred.

The target application uses a React SPA calling thin API controllers backed by entity services and EF Core, without a separate repository layer. Those resource controllers and services are planned. Docker Compose currently runs only PostgreSQL; the API runs on the host.

## Prerequisites

- .NET 8 SDK.
- Docker with Docker Compose support and a running Docker engine.
- Git.
- A free local port `15432` for PostgreSQL and `5094` for the API.

The commands below assume Bash on Linux, macOS, or WSL and run from the repository root. Node.js is not required for the current backend-only implementation.

## Local development setup

### 1. Configure local environment variables

```bash
cp .env.example .env
chmod 600 .env
```

Edit `.env` locally. Replace the sample PostgreSQL values and update `ConnectionStrings__DefaultConnection` with matching database, username, and password values. The host-run API uses `Host=127.0.0.1;Port=15432`. Preserve valid Bash quoting and Npgsql connection-string escaping when using special characters.

Keep real credentials in the ignored `.env` only. Do not commit them or paste connection strings into logs, issues, or screenshots. `.env.example` contains examples, not production credentials.

Docker Compose reads `.env` automatically. ASP.NET Core does not: export the settings into the API process environment in each new terminal session:

```bash
set -a
source .env
set +a
```

Only source your own trusted local `.env`. ASP.NET Core maps `ConnectionStrings__DefaultConnection` to `ConnectionStrings:DefaultConnection`; `Program.cs` reads that value and configures `UseNpgsql`.

### 2. Start PostgreSQL

```bash
docker compose up -d postgres
docker compose ps
```

Compose publishes development PostgreSQL on `127.0.0.1:15432` and stores data in the `postgres_data` named volume. The loopback binding restricts access to the Docker host. Production PostgreSQL should use a private network. Initialization variables take effect when the database volume is first initialized. Editing `.env` leaves the existing database credentials in place. Keep local settings consistent with that database and preserve the named volume when recreating the container.

### 3. Restore dependencies and local tools

```bash
dotnet restore DiyPlanner.sln
dotnet tool restore
dotnet ef --version
```

The repository tool manifest pins `dotnet-ef` to **8.0.31**; no global EF tool installation is required.

### 4. Apply the existing migrations

With PostgreSQL running and the environment exported:

```bash
dotnet ef database update --project backend/DiyPlanner.Api --context AppDbContext
```

This applies the checked-in `InitialIdentityCreate` migration and records it in `__EFMigrationsHistory`. Review migration changes before applying them. Migrations are not applied automatically by API startup. Development user seeding requires the Identity tables to exist.

### 5. Start the API

```bash
dotnet run --project backend/DiyPlanner.Api --launch-profile http
```

The `http` launch profile selects Development and listens at `http://localhost:5094`. Swagger UI is available at `http://localhost:5094/swagger`. Development startup seeds the passwordless user only if its fixed ID is absent.

For the HTTPS launch profile, trust the .NET development certificate as appropriate for your platform and use `--launch-profile https`.

## Available API endpoints

| Method | Path | Purpose |
| --- | --- | --- |
| GET | `/health` | Returns `{"status":"healthy"}`; does not test database connectivity |
| GET | `/swagger/index.html` | Swagger UI, Development only |
| GET | `/swagger/v1/swagger.json` | OpenAPI document, Development only |

```bash
curl http://localhost:5094/health
```

The health request is also provided in `backend/DiyPlanner.Api/DiyPlanner.Api.http`. The [planning API reference](dev-docs/API.md) covers projects, steps, materials, resource links, and project summaries. Planning routes are available only in Development while production authentication is pending.

## Build and automated tests

```bash
dotnet build DiyPlanner.sln
dotnet test DiyPlanner.sln
```

The solution includes unit tests, production route tests, and PostgreSQL-backed HTTP integration tests. Set `DIYPLANNER_TEST_POSTGRES` to a dedicated disposable PostgreSQL server connection to run the database tests. The fixture applies migrations to generated test databases and removes those databases at teardown. Without the variable, the PostgreSQL tests are skipped. See the [disposable PostgreSQL setup](dev-docs/ARCHITECTURE.md#testing).

## Development progress

- **Step 1 complete:** repository scaffolding, health endpoint, and local PostgreSQL.
- **Step 2 complete:** EF Core/Npgsql configuration, local EF tooling, and applied Identity migration in the existing local database.
- **Step 3 complete:** Identity Core services, development user seeding, `ICurrentUser`, and environment guards.
- **Backend MVP implemented:** planning schema, scoped CRUD, step completion, purchase tracking, resource links, and project summaries.
- **Upcoming:** authentication, CI, name search, and frontend integration.

## Project documentation

- [Product Requirements](dev-docs/PRD.md)
- [Technical Architecture](dev-docs/ARCHITECTURE.md)
- [Implementation Roadmap](dev-docs/ROADMAP.md)
