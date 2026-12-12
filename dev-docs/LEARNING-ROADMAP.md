# DIY Project Planner learning roadmap

The implemented application and the learner's progress are separate. Mark a unit complete after reproducing it from a fresh checkout or explaining it independently. Use disposable local PostgreSQL and synthetic data for exercises.

| Unit | Trace these files | Active recall and practice |
| --- | --- | --- |
| 1. Trace a request | `frontend/src/features/projects.tsx`, `frontend/src/api/client.ts`, `backend/DiyPlanner.Api/Controllers/ProjectsController.cs`, `Services/ProjectService.cs` | Explain where validation happens and where the owner filter is applied. Diagram one create request, then reproduce a validation failure locally and trace the response back to the form. |
| 2. Model the database | `backend/DiyPlanner.Api/Data/AppDbContext.cs`, `Models/`, `Migrations/`, `DiyPlanner.Api.Tests/StepApiTests.cs` | Draw the ERD without reading it. Explain why array order is insufficient for step positions. In a disposable database, prove a duplicate position and a two-parent link are rejected. |
| 3. Identity and session security | `backend/DiyPlanner.Api/Program.cs`, `Controllers/AuthController.cs`, `Services/ClaimsCurrentUser.cs`, `Services/ValidateCsrfFilter.cs`, `frontend/src/features/auth.tsx` | Compare a cookie, a CSRF token, and an Identity security stamp. Explain 401, 403, and owner-scoped 404. Debug a missing CSRF header and a session invalidated by logout. |
| 4. Frontend state and UX | `frontend/src/main.tsx`, `features/workspace.tsx`, `features/collections.tsx`, `components/editor.tsx`, `style.css` | Explain URL state, server query state, and modal state. Exercise a deep link and mobile width. Implement a small accessibility improvement and verify it using only a keyboard. |
| 5. Summaries and totals | `backend/DiyPlanner.Api/Services/ProjectService.cs`, `Services/MaterialService.cs`, `frontend/src/features/metrics.ts`, `DiyPlanner.Api.Tests/ProjectSummaryTests.cs` | Explain the impact of nullable actual cost and fixed precision. Independently test an empty project and a zero actual-cost material. |
| 6. Test pyramid and GitHub | `backend/DiyPlanner.Api.Tests/ProjectApiFixture.cs`, `frontend/e2e/planner.spec.ts`, `frontend/src/api/client.test.ts`, `.github/workflows/` | Explain why a real PostgreSQL fixture is needed. Break a local test intentionally, diagnose it, then restore it. Open a practice branch with a design note and trace required checks. |
| 7. Build and operate | `Dockerfile`, `scripts/verify-production.sh`, `backend/DiyPlanner.Api/ProductionDeployment.cs`, `dev-docs/PRODUCTION.md` | Explain Docker stages, the reverse proxy, host filtering, TLS certificate chains and key wrapping. Reproduce a local port or Host mismatch, and rehearse a PostgreSQL restore in a disposable destination. |

## Independent projects

1. Add a project name filter without affecting owner scoping. Write a failing integration test first and then verify the UI's empty state.
2. Add pagination with a stable sort order. Verify behavior when a project is added between requests.
3. Design an atomic step reorder before coding. Explain how uniqueness and transaction boundaries affect swaps.
4. Prototype a personal data export. Decide what fields leave the system and test cross-account denial.

## Interview prompts

- Where would you enforce project ownership if more endpoints were added?
- What fails when the wrapping certificate and the database key ring no longer match?
- Why is a health endpoint a poor proof of database connectivity in this system?
- What makes an application rollback unsafe after a migration?
- How do you distinguish a client TLS problem from an HTTP host-filter problem?
- Which design choices would change under a multi-instance or paid hosting plan?

Use the [case study](CASE-STUDY.md) and [implementation roadmap](ROADMAP.md) as references after attempting each exercise. Keep your completion notes in your vault.
