<!-- Last updated: 2026-12-09 -->
<!-- Last change: Completed Project CRUD and recorded the independent Step CRUD learning milestone -->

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

- [x] **Step 3: Seeded user and ICurrentUser abstraction**
  Seed one temporary/default `ApplicationUser` row at startup with a fixed, well-known Id. Implement `ICurrentUser` and its `SeededCurrentUser` implementation, registered in DI. This is the foundation every later entity's ownership depends on.
  Architecture reference: "Current User & Future Authentication".

  **Acceptance Criteria**:
  - **Given** a fresh database, **When** the API starts in Development, **Then** the seeded `ApplicationUser` row exists.
  - **Given** any service resolves `ICurrentUser`, **When** it reads `UserId`, **Then** it gets the seeded user's Id without any hard-coded literal in the service itself.

- [x] **Planning schema for Steps 4–7**
  Implemented `Project`, `Step`, `Material`, and `ResourceLink` in the EF Core model and generated `AddProjectPlanningSchema`. See the [database schema](ARCHITECTURE.md#database-schema) for the ERD and table reference. Verified the schema, data constraints, delete behavior, rollback, and reapplication on disposable PostgreSQL 16. Applied the verified migration to local `diyplanner` and confirmed that the existing Identity data and seeded user were preserved.

- [x] **Step 4: Project service and API**
  Implemented list/detail/create/update/status/delete with explicit DTOs, current-user scoping, category/status filtering, and stable newest-first ordering. PostgreSQL-backed HTTP tests cover validation, ordering, cross-user isolation, timestamps, and cascade deletion. Study this implementation before starting Step 5. Review and record the database and Project API as separate Git milestones.

  **Acceptance Criteria**:
  - **Given** a project is created, **When** `GET /api/projects/{id}` is called, **Then** the project's `Name`, `Description`, `Category`, and `Status` are returned.
  - **Given** a project owned by a different user, **When** it is requested, **Then** the API returns 404, not 403 or the project data.
  - **Given** a project is deleted, **When** it is requested again, **Then** the API returns 404.

- [ ] **Step 5: Step API, ordering, and completion**
  Independently implement Step CRUD using Project CRUD as the reference. Add step DTOs, `IStepService`/`StepService` (CRUD, completion toggle, and reordering that preserves the position invariant), and a nested `StepsController` under `/api/projects/{projectId}/steps`. Write unit tests for reordering logic and progress derivation, and integration tests that the unique constraint holds across insert/delete/reorder operations.
  Architecture reference: Database schema > `Step.Position` uniqueness.

  **Acceptance Criteria**:
  - **Given** a project with 3 steps, **When** a step is marked complete, **Then** the project's derived progress reflects "1 of 3 steps done" without any manually-set progress field.
  - **Given** a project with steps in positions 1-3, **When** a step is reordered to a new position, **Then** all affected steps end up with distinct, contiguous positions and no `(ProjectId, Position)` collision occurs.
  - **Given** a step is deleted from the middle of the order, **When** the remaining steps are listed, **Then** their positions are still contiguous starting from 1.

- [ ] **Step 6: Material entity and cost aggregation**
  Add material DTOs, `IMaterialService`/`MaterialService` (CRUD plus per-project estimated-vs-actual cost aggregation), and a nested `MaterialsController`. Write unit tests for the aggregation logic (including the nullable-`ActualCost` case) and integration tests for CRUD and ownership.

  **Acceptance Criteria**:
  - **Given** a project with materials totaling $100 estimated and $80 actual (one material not yet purchased and with a null `ActualCost`), **When** the project's cost totals are requested, **Then** the estimated total is $100 and the actual total only sums materials with a non-null `ActualCost`.
  - **Given** a material is marked purchased, **When** the materials list is requested, **Then** purchased and not-yet-purchased materials are distinguishable in the response.

- [ ] **Step 7: ResourceLink entity with the exactly-one-parent rule**
  Add resource link DTOs, `IResourceLinkService`/`ResourceLinkService` (validates exactly one of `ProjectId`/`StepId` before insert/update), and controllers for `GET/POST /api/projects/{projectId}/links`, `GET/POST /api/projects/{projectId}/steps/{stepId}/links`, and the shared `PUT/DELETE /api/links/{linkId}`. Write unit tests for the parent-validation logic and an integration test that the DB check constraint rejects a direct violation.
  Architecture reference: Database schema > `ResourceLink` exactly-one-parent invariant.

  **Acceptance Criteria**:
  - **Given** a request to create a link with both `ProjectId` and `StepId` set, **When** it is submitted, **Then** the API returns 400 without hitting the database.
  - **Given** a project-level link and a step-level link both exist, **When** each is fetched from its respective endpoint, **Then** both are returned correctly with their label and URL.

- [ ] **Step 8: Project discovery (search and filter)**
  Extend `GET /api/projects` with name search. Exercise search on its own and with the existing category and status filters.

  **Acceptance Criteria**:
  - **Given** projects named "Deck Rebuild" and "Kitchen Sink", **When** `GET /api/projects?search=deck` is called, **Then** only "Deck Rebuild" is returned.
  - **Given** projects in multiple categories and statuses, **When** `category` and `status` are both supplied, **Then** only projects matching both filters are returned.

- [ ] **Step 9: Project detail aggregation endpoint**
  Assemble a single project-detail response DTO that combines the project's own fields with derived step-completion progress and material cost totals in one call, so the frontend doesn't need three round trips to render the detail view. This composes the services from Steps 4-6 rather than adding new business logic.

  **Acceptance Criteria**:
  - **Given** a project with steps and materials, **When** `GET /api/projects/{id}` (or a dedicated detail route) is called, **Then** the response includes step-completion progress and estimated/actual cost totals alongside the project fields.

- [ ] **Step 10: CI pipeline**
  Add a GitHub Actions workflow that restores, builds, and runs the full xUnit suite (unit and integration, with a disposable PostgreSQL service configured through `DIYPLANNER_TEST_POSTGRES`) on every push and pull request.

  **Acceptance Criteria**:
  - **Given** a pull request with a failing test, **When** CI runs, **Then** the check fails and blocks merge.
  - **Given** a pull request with all tests passing, **When** CI runs, **Then** the check succeeds.

- [ ] **Step 11: Frontend scaffold and API connectivity**
  Scaffold the React app with Vite, set up the project structure (routing, an API client/config pointing at the backend), and confirm connectivity by calling the health-check endpoint from Step 1. No feature UI yet.

  **Acceptance Criteria**:
  - **Given** the frontend dev server is running against the containerized API, **When** the app loads, **Then** it successfully calls the API and displays a connected/healthy state.

- [ ] **Step 12: Project list view**
  Build the project list page: fetch and display projects, create a new project, delete a project, and wire up search (by name) and filter (by category, by status) controls against the Step 8 endpoint.

  **Acceptance Criteria**:
  - **Given** the project list page, **When** a new project is created via the UI, **Then** it appears in the list without a manual page refresh.
  - **Given** the search box, **When** a name substring is typed, **Then** the list updates to show only matching projects.
  - **Given** the category and status filter controls, **When** either is set, **Then** the list updates to reflect the filtered results.

- [ ] **Step 13: Project detail view (steps)**
  Build the project detail page: show project fields (with edit), the derived progress indicator, and the ordered step list with mark-complete toggles and reordering (e.g. drag-and-drop or up/down controls) wired to Step 5's endpoints.

  **Acceptance Criteria**:
  - **Given** the project detail page, **When** a step is marked complete, **Then** the progress indicator updates to reflect the new completed/total count.
  - **Given** the step list, **When** a step is reordered, **Then** the new order persists after a page refresh.

- [ ] **Step 14: Materials UI**
  Add the materials section to the project detail page: add/edit/delete materials, toggle purchased status, and display the aggregated estimated-vs-actual cost totals from Step 6/9.

  **Acceptance Criteria**:
  - **Given** a material is added with an estimated cost, **When** the materials list is viewed, **Then** the project's estimated total updates accordingly.
  - **Given** a material is marked purchased with an actual cost, **When** the materials list is viewed, **Then** it is visually distinguishable from not-yet-purchased materials and the actual total updates.

- [ ] **Step 15: Resource links UI**
  Add resource link management at both the project level (general resources section) and the step level (per-step resources), including add/edit/delete and opening a link from the UI.

  **Acceptance Criteria**:
  - **Given** a project-level link is added, **When** the project detail page is viewed, **Then** the link is listed and clicking it opens the URL.
  - **Given** a step-level link is added, **When** that step is viewed, **Then** the link appears under that step specifically, not under the project's general resources.

- [ ] **Step 16: Full Docker Compose integration**
  Add a `Dockerfile` for the API and extend `docker-compose.yml` to run the API and PostgreSQL together (frontend continues to run via its own dev server against the containerized API, per the architecture doc).

  **Acceptance Criteria**:
  - **Given** a fresh clone, **When** `docker compose up` is run, **Then** the API and PostgreSQL both start and the API successfully connects to the database.

- [ ] **Step 17: Deploy the MVP to Render**
  Set up a Render Web Service (API, built from the Dockerfile), a Render Static Site (frontend production build), and Render's managed PostgreSQL. Configure connection strings and `ASPNETCORE_ENVIRONMENT=Production` in the Render dashboard, and confirm auto-deploy from `main` (gated by the Step 10 CI check) works end to end.

  **Acceptance Criteria**:
  - **Given** a push to `main` with a green CI run, **When** Render's auto-deploy triggers, **Then** the live site reflects the change within the deploy's normal timeframe.
  - **Given** the deployed app, **When** a project is created, its steps marked complete, and materials added through the live URL, **Then** the full flow works end to end against production data.

- [ ] **Step 18 (post-MVP phase): Authentication with ASP.NET Core Identity**
  Out of scope for the v1 MVP; the PRD calls this out as the immediately-following phase. Wire up ASP.NET Core Identity registration/login, authentication middleware, and register `HttpContextCurrentUser` for authenticated callers and enable the Project routes under authenticated endpoint authorization. Per the architecture doc, the service-layer ownership logic itself doesn't change, but this phase does add Identity configuration, middleware, registration/login endpoints, and frontend auth UI (login/register forms, auth-aware routing).

  **Acceptance Criteria**:
  - **Given** an unauthenticated request, **When** any project endpoint is called, **Then** the API returns 401.
  - **Given** two registered users, **When** each creates projects and lists their own projects, **Then** neither sees the other's data.
  - **Given** a user registers and logs in through the frontend, **When** they use the app, **Then** all their data is scoped to their account with no visible change to any other feature's behavior.
