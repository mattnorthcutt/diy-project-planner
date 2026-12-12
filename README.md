# DIY Project Planner

**[Open the live demo](https://diy-project-planner.onrender.com)**

A full-stack application for organizing hands-on projects, from home repairs and car maintenance to PC builds and crafts. The goal is to keep project steps, materials, costs, and useful resources together so it is easy to resume work after a break.

## The problem

DIY plans often end up scattered across notes, shopping lists, browser tabs, and memory. DIY Project Planner provides one place to see what is finished, what comes next, what still needs purchasing, and how costs compare with the original estimate.

## Current features

- Owner-scoped projects, ordered steps, materials, resource links, and project summaries.
- ASP.NET Core Identity registration, login, current-user retrieval, and logout using an HTTPS session cookie.
- PostgreSQL 16 and EF Core migrations for Identity and planning data.
- Public health endpoint, Development Swagger, and PostgreSQL-backed API tests.

- Responsive workspace with dashboard filters, step progress, material purchase status and estimated versus actual cost totals.
- Project- and step-level resource links with URL validation.

The live application runs as one Docker web service on Render Free with Neon Free PostgreSQL. The deployed application commit is [`9225a18`](https://github.com/mattnorthcutt/diy-project-planner/commit/9225a18eded612b076c603bfa9b2d96bb43bd253).

## Technology stack

| Area | Technology | Status |
| --- | --- | --- |
| Backend | C#, .NET 10, ASP.NET Core Web API | Implemented backend |
| Persistence | EF Core 10.0, Npgsql provider 10.0 | Configured |
| Database | PostgreSQL 16, Docker Compose | Local development |
| Identity | ASP.NET Core Identity | Cookie sessions and authorization |
| Tests | xUnit | Unit and PostgreSQL-backed API tests |
| Frontend | React 19, TypeScript, Vite, Tailwind CSS | Implemented |
| Verification | GitHub Actions | Backend and frontend CI |

## Repository structure

```text
DIY Project Planner/
├── .config/dotnet-tools.json       # Pinned local EF Core CLI
├── backend/
│   ├── DiyPlanner.Api/
│   │   ├── Controllers/           # Auth, health, and planning endpoints
│   │   ├── Data/                  # AppDbContext
│   │   ├── Migrations/            # Identity and planning migrations
│   │   ├── Models/                # Users and planning entities
│   │   ├── Services/              # Claims-based caller and planning services
│   │   └── Program.cs             # Service registration and startup
│   └── DiyPlanner.Api.Tests/       # API and database tests
├── dev-docs/                      # Requirements, architecture, roadmap
├── .env.example                   # Example local settings only
├── DiyPlanner.sln
└── docker-compose.yml             # PostgreSQL service
```

## Architecture overview

ASP.NET Core Identity stores accounts in PostgreSQL through `AppDbContext`. A scoped `ICurrentUser` reads the authenticated Identity ID claim. Planning services use that ID to constrain project and child resource queries. The production container serves the SPA and API under one HTTPS origin, with relative `/api` URLs. See the [architecture](dev-docs/ARCHITECTURE.md#authentication-and-current-user).

```mermaid
flowchart LR
    Browser -->|HTTPS| Render[Render TLS edge]
    Render -->|Internal HTTP| App[ASP.NET Core serves React and API]
    App -->|TLS: app data and encrypted key ring| Neon[(Neon Free PostgreSQL)]
```

### Database relationships

```mermaid
erDiagram
    ASP_NET_USERS ||--o{ PROJECTS : owns
    PROJECTS ||--o{ STEPS : contains
    PROJECTS ||--o{ MATERIALS : budgets
    PROJECTS o|--o{ RESOURCE_LINKS : groups
    STEPS o|--o{ RESOURCE_LINKS : references
```

Each resource link belongs to exactly one project or step. A database constraint enforces that choice. A unique index on project ID and position prevents duplicate step positions. See the [technical case study](dev-docs/CASE-STUDY.md) for schema and security decisions.

### Screenshots

![Desktop dashboard with project filters and summary cards](dev-docs/assets/frontend/desktop-dashboard.png)

![Mobile workspace with project progress](dev-docs/assets/frontend/mobile-workspace.png)

See the [full gallery](dev-docs/FRONTEND.md) for registration, login, workspace, steps, materials and resources on desktop and mobile.

## Prerequisites

- .NET 10 SDK.
- Docker with Docker Compose support and a running Docker engine.
- Git.
- A free local port `15432` for PostgreSQL and `7209` for the HTTPS API.

The commands below assume Bash on Linux, macOS, or WSL and run from the repository root. The frontend uses Node.js 24.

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

Compose publishes development PostgreSQL on `127.0.0.1:15432` and stores data in the `postgres_data` named volume. The loopback binding restricts access to the Docker host. Initialization variables take effect when the database volume is first initialized. Editing `.env` leaves the existing database credentials in place. Keep local settings consistent with that database and preserve the named volume when recreating the container.

### 3. Restore dependencies and local tools

```bash
dotnet restore DiyPlanner.sln
dotnet tool restore
dotnet ef --version
```

The repository tool manifest pins `dotnet-ef` to **10.0.16**; no global EF tool installation is required.

### 4. Apply the existing migrations

With PostgreSQL running and the environment exported:

```bash
dotnet ef database update --project backend/DiyPlanner.Api --context AppDbContext
```

The EF command applies the checked-in Identity and planning migrations and records them in `__EFMigrationsHistory`. Apply migrations before serving traffic.

### 5. Start the API

Trust the .NET development certificate on your platform and start the API.

```bash
dotnet run --project backend/DiyPlanner.Api --launch-profile https
curl https://localhost:7209/health
```

Swagger is available at `https://localhost:7209/swagger` in Development. Create your own account before accessing planning routes. Data previously owned by the passwordless development account remains under that original owner.

## API overview

| Route family | Purpose |
| --- | --- |
| `/api/auth` | Registration, sessions, and antiforgery tokens |
| `/api/projects` | Owner-scoped projects, filters, and summaries |
| Nested project and step routes | Ordered steps, materials, and resource links |
| `GET /health` | Public process health |

Identity uses Secure, HttpOnly, SameSite Strict cookies. A separate antiforgery token is required for writes. Logout rotates the security stamp, invalidating previously issued tickets. Ownership remains enforced by service queries. See the [API reference](dev-docs/API.md) and [technical case study](dev-docs/CASE-STUDY.md).

The React development server uses a locally trusted HTTPS certificate and proxies API calls to Kestrel. See the [frontend setup](dev-docs/FRONTEND.md#develop-locally) for the certificate and Node commands.

## Build and automated tests

```bash
dotnet build DiyPlanner.sln
dotnet test DiyPlanner.sln
```

The solution tests public health and anonymous access and uses real Identity cookies for PostgreSQL-backed HTTP integration tests. Set `DIYPLANNER_TEST_POSTGRES` to a dedicated disposable PostgreSQL server connection to run the database tests. The fixture applies migrations to generated test databases and removes those databases at teardown. Without the variable, the PostgreSQL tests are skipped. See the [disposable PostgreSQL setup](dev-docs/ARCHITECTURE.md#testing).

## Testing and release workflow

GitHub Actions runs Release builds and PostgreSQL-backed xUnit integration tests. Frontend CI runs type checking, linting, Vitest, a Vite build, and desktop and mobile Playwright scenarios. The frontend check also builds the Docker image, applies migrations to an empty PostgreSQL database over verified TLS, runs the browser scenarios through the HTTPS edge, and checks session and CSRF survival across full container replacement under Render Free resource caps.

To reproduce the image checks, install the frontend's locked dependencies and Chromium and run the production verification script from the repository root.

```bash
(cd frontend && npm ci && npx playwright install --with-deps chromium)
bash scripts/verify-production.sh
```

Protected main requires a pull request and successful backend and frontend checks. Production promotion is a deliberate deployment of a verified main commit after review of its migration SQL. See the [production deployment and rollback runbook](dev-docs/PRODUCTION.md).

## Engineering decisions and tradeoffs

- A single HTTPS origin keeps the SPA and API on the same cookie boundary.
- PostgreSQL constraints protect invariants when concurrent requests reach the database.
- Encrypted database-backed Data Protection keys survive app replacement. Recovery also requires the separately backed-up wrapping certificate.
- Manual promotion sequences the migration before the verified application commit. Free hosting limits availability and recovery windows.

## Limitations and roadmap

The free hosting tiers can sleep or suspend at usage limits. Accounts currently use handles and passwords, with no self-service recovery, MFA, or email verification. Core planning is private to each account. Project name search, collaboration, and data export are future work. See the [roadmap](dev-docs/ROADMAP.md).

## Project documentation

- [Product Requirements](dev-docs/PRD.md)
- [Technical Architecture](dev-docs/ARCHITECTURE.md)
- [Implementation roadmap](dev-docs/ROADMAP.md)
- [Independent learning roadmap](dev-docs/LEARNING-ROADMAP.md)
- [Portfolio and demonstration materials](dev-docs/PORTFOLIO.md)

## React frontend

The [frontend guide](dev-docs/FRONTEND.md) covers the React architecture, local HTTPS setup, browser tests, and same-origin release requirements.
