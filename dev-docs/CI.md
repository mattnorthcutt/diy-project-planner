# Verification in GitHub Actions

Backend CI runs on pull requests and pushes to `main`. On a GitHub-hosted Linux runner it restores the solution, builds Release, and runs the full xUnit suite. A PostgreSQL 16 service gets a temporary published port and is checked for readiness before the job runs. The test process receives that port through `DIYPLANNER_TEST_POSTGRES`. Each integration fixture creates its own database, applies migrations, and drops the database at teardown. GitHub discards the service at the end of the job.

The job uses a disposable PostgreSQL instance and no production credentials. Trust authentication is confined to this job service. The GitHub token has read access to content and checkout does not persist its credentials.

Run the same commands locally with `DIYPLANNER_TEST_POSTGRES` pointing to a dedicated disposable server whose account can create databases.

```bash
dotnet restore DiyPlanner.sln
dotnet build DiyPlanner.sln --configuration Release --no-restore -m:1
dotnet test DiyPlanner.sln --configuration Release --no-build --no-restore -m:1
```

GitHub Actions must be enabled and allowed to run the pinned checkout and setup actions. The main ruleset requires the **Build and PostgreSQL tests** job. The frontend workflow runs type checking, lint, Vitest, a production build, and Playwright against the Production API and disposable PostgreSQL. Its job is **Frontend build and browser tests**. See the [frontend guide](FRONTEND.md#verify) for the local equivalent. The workflows only verify changes.

The frontend check also exercises the Docker image with an HTTPS reverse proxy and a disposable TLS PostgreSQL server. It applies the release SQL, reruns both Playwright viewports and verifies PostgreSQL-encrypted keys and session continuity across complete container replacement under 512 MiB and 0.1 CPU limits. The release operator selects the exact verified merge SHA in Render. See the [production runbook](PRODUCTION.md).
