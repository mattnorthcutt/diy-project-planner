<!-- Last updated: 2026-12-10 -->
<!-- Last change: Recorded the supported runtime and authenticated frontend MVP -->

# DIY Project Planner - Implementation Roadmap

Generated from: dev-docs/PRD.md, dev-docs/ARCHITECTURE.md

## Steps

- [x] **Step 1: Repo scaffolding and local Postgres via Docker**
  Create the solution structure: `backend/DiyPlanner.Api` (ASP.NET Core Web API project) and `frontend` (empty for now, scaffolded in Step 11). Add a root `docker-compose.yml` that runs PostgreSQL for local development. Add a `.gitignore` suited to .NET + Node. No application logic yet, just a runnable skeleton and a database to connect to.

  **Acceptance Criteria**:
  - **Given** the repo is freshly cloned, **When** `docker compose up` is run, **Then** a PostgreSQL container starts and is reachable on the configured port.
  - **Given** the API project, **When** it is run locally, **Then** it starts and responds on a basic health-check endpoint (e.g. `GET /health`).

- [x] **Step 2: EF Core, PostgreSQL, and Identity-compatible database foundation**
  Add EF Core and the Npgsql provider. Create `ApplicationUser : IdentityUser` and `AppDbContext : IdentityDbContext<ApplicationUser>`, configure the PostgreSQL connection, and create and apply the initial EF Core migration containing the Identity schema (`AspNetUsers` and friends). This step establishes the database foundation only; the seeded current-user abstraction is not implemented here.

  **Acceptance Criteria**:
  - **Given** a fresh PostgreSQL database, **When** the initial migration is applied, **Then** it succeeds and the database contains the expected Identity schema (`AspNetUsers` and related tables).
  - **Given** the API starts in Development, **When** it connects to PostgreSQL, **Then** the connection succeeds using the configured connection string.

- [x] **Step 3: Establish the ICurrentUser abstraction**
  The original backend used a temporary seeded account while planning routes were development-only. Cookie authentication replaces the fixed caller with claims-based resolution in all environments. See [authentication and current user](ARCHITECTURE.md#authentication-and-current-user).

- [x] **Planning schema for Steps 4–7**
  Implemented `Project`, `Step`, `Material`, and `ResourceLink` in the EF Core model and generated `AddProjectPlanningSchema`. See the [database schema](ARCHITECTURE.md#database-schema) for the ERD and table reference. Verified the schema, data constraints, delete behavior, rollback, and reapplication on disposable PostgreSQL 16. Applied the verified migration to local `diyplanner` and confirmed that the existing Identity data and seeded user were preserved.

- [x] **Step 4: Project service and API**
  Implemented list/detail/create/update/status/delete with explicit DTOs, current-user scoping, category/status filtering, and stable newest-first ordering. PostgreSQL-backed HTTP tests cover validation, ordering, cross-user isolation, timestamps, and cascade deletion. Study this implementation before starting Step 5. Review and record the database and Project API as separate Git milestones.

  **Acceptance Criteria**:
  - **Given** a project is created, **When** `GET /api/projects/{id}` is called, **Then** the project's `Name`, `Description`, `Category`, and `Status` are returned.
  - **Given** a project owned by a different user, **When** it is requested, **Then** the API returns 404, not 403 or the project data.
  - **Given** a project is deleted, **When** it is requested again, **Then** the API returns 404.

- [x] **Step 5: Step API, ordering, and completion**
  Implemented nested CRUD, completion PATCH, ordered positions, and completed/total counts. PostgreSQL tests cover ordering, ownership, and duplicate position conflicts. Bulk reorder and automatic compaction remain follow-ups.

- [x] **Step 6: Material entity and cost aggregation**
  Implemented nested CRUD, purchase PATCH, and project material totals. PostgreSQL tests cover decimal precision, unknown actual cost, ownership, and totals after writes.

- [x] **Step 7: ResourceLink entity with the exactly-one-parent rule**
  Implemented project and step resource-link collections and item routes. PostgreSQL tests verify both parent paths, HTTP(S) validation, cross-owner isolation, database constraints, and cascade deletion.

- [ ] **Step 8: Project discovery (search and filter)**
  Extend `GET /api/projects` with name search. Exercise search on its own and with the existing category and status filters.

  **Acceptance Criteria**:
  - **Given** projects named "Deck Rebuild" and "Kitchen Sink", **When** `GET /api/projects?search=deck` is called, **Then** only "Deck Rebuild" is returned.
  - **Given** projects in multiple categories and statuses, **When** `category` and `status` are both supplied, **Then** only projects matching both filters are returned.

- [x] **Step 9: Project detail aggregation endpoint**
  GET `/api/projects/{id}/summary` projects the owned project, step progress, and material totals in one SQL statement. PostgreSQL tests verify populated, empty, and inaccessible projects.

- [x] **Step 10: CI pipeline**
  Add a GitHub Actions workflow that restores, builds, and runs the full xUnit suite (unit and integration, with a disposable PostgreSQL service configured through `DIYPLANNER_TEST_POSTGRES`) on every push and pull request.

  **Acceptance Criteria**:
  - **Given** a pull request with a failing test, **When** CI runs, **Then** the check fails and blocks merge.
  - **Given** a pull request with all tests passing, **When** CI runs, **Then** the check succeeds.

- [x] **Step 11: Frontend scaffold and API connectivity**
  The React Router application uses a typed same-origin client and resolves the session through GET `/api/auth/me`.

  **Acceptance Criteria**:
  - **Given** the frontend dev server proxies the HTTPS API, **When** the app loads, **Then** it resolves the current session and opens sign-in or the requested protected page.

- [x] **Step 12: Project list view**
  Build the project list page: fetch and display projects, create a new project, delete a project, and edit projects, and use the category and status filters supported by the API. Name search is tracked in #20.

  **Acceptance Criteria**:
  - **Given** the project list page, **When** a new project is created via the UI, **Then** it appears in the list without a manual page refresh.
  - **Given** the category and status filter controls, **When** either is set, **Then** the list updates to reflect the filtered results.

- [x] **Step 13: Project detail view (steps)**
  Build the project detail page: show project fields (with edit), the derived progress indicator, and the ordered step list with mark-complete toggles and individual position edits wired to the steps endpoint. Bulk reordering is tracked in #20.

  **Acceptance Criteria**:
  - **Given** the project detail page, **When** a step is marked complete, **Then** the progress indicator updates to reflect the new completed/total count.
  - **Given** the step list, **When** a step is reordered, **Then** the new order persists after a page refresh.

- [x] **Step 14: Materials UI**
  Add the materials section to the project detail page: add/edit/delete materials, toggle purchased status, and display the aggregated estimated-vs-actual cost totals from Step 6/9.

  **Acceptance Criteria**:
  - **Given** a material is added with an estimated cost, **When** the materials list is viewed, **Then** the project's estimated total updates accordingly.
  - **Given** a material is marked purchased with an actual cost, **When** the materials list is viewed, **Then** it is visually distinguishable from not-yet-purchased materials and the actual total updates.

- [x] **Step 15: Resource links UI**
  Add resource link management at both the project level (general resources section) and the step level (per-step resources), including add/edit/delete and opening a link from the UI.

  **Acceptance Criteria**:
  - **Given** a project-level link is added, **When** the project detail page is viewed, **Then** the link is listed and clicking it opens the URL.
  - **Given** a step-level link is added, **When** that step is viewed, **Then** the link appears under that step specifically, not under the project's general resources.

- [ ] **Step 16: Full Docker Compose integration**
  Add a `Dockerfile` for the API and extend `docker-compose.yml` to run the API and PostgreSQL together (frontend continues to run via its own dev server against the containerized API, per the architecture doc).

  **Acceptance Criteria**:
  - **Given** a fresh clone, **When** `docker compose up` is run, **Then** the API and PostgreSQL both start and the API successfully connects to the database.

- [x] **Step 17: Deploy the MVP to Render**
  Render Free serves the frontend and API under one HTTPS origin. Neon Free holds application data and the encrypted key ring. Production uses manual deployment of the verified SHA after controlled migrations. See the [production runbook](PRODUCTION.md).

- [x] **Step 18: Merge ASP.NET Core Identity authentication**
  Registration, login, logout, current-user resolution, secure cookies, CSRF protection, and production HTTP tests merged in PR #22. The frontend uses the same-origin cookie contract.

  **Acceptance Criteria**:
  - Anonymous planning requests return 401 without redirecting.
  - Authenticated users can use only their own planning resources.
  - Unsafe cookie-authenticated requests require a valid CSRF token and logout invalidates the old session.

- [x] **Upgrade to a supported .NET runtime before deployment**
  PR #24 moved the backend to .NET 10 LTS. The original migrations apply, the current model has no pending schema changes, and the complete PostgreSQL suite passes.

## Post-release priorities

1. Rehearse database and key-ring recovery, review logs and quotas, and track certificate expiration.
2. Study the application and document independently reproduced work. [Learning roadmap](LEARNING-ROADMAP.md)
3. Evaluate project name search, pagination, and transactional bulk reordering. [Issue #20](https://github.com/mattnorthcutt/diy-project-planner/issues/20)
4. Evaluate account recovery and personal data export before collaboration.
