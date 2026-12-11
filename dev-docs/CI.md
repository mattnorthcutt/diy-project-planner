# Backend verification in GitHub Actions

Backend CI runs on pull requests and pushes to `main`. On a GitHub-hosted Linux runner it restores the solution, builds Release, and runs the full xUnit suite. A PostgreSQL 16 service gets a temporary published port and is checked for readiness before the job runs. The test process receives that port through `DIYPLANNER_TEST_POSTGRES`. Each integration fixture creates its own database, applies migrations, and drops the database at teardown. GitHub discards the service at the end of the job.

The job uses a disposable PostgreSQL instance and no production credentials. Trust authentication is confined to this job service. The GitHub token has read access to content and checkout does not persist its credentials.

Run the same commands locally with `DIYPLANNER_TEST_POSTGRES` pointing to a dedicated disposable server whose account can create databases.

```bash
dotnet restore DiyPlanner.sln
dotnet build DiyPlanner.sln --configuration Release --no-restore -m:1
dotnet test DiyPlanner.sln --configuration Release --no-build --no-restore -m:1
```

GitHub Actions must be enabled and allowed to run GitHub's checkout and setup-dotnet actions. The repository owner can require the **Build and PostgreSQL tests** check through the main branch ruleset once the workflow lands and has produced a check run. Updating the ruleset requires separate owner approval. The workflow does not deploy the application.
