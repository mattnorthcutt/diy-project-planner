# Production deployment runbook

## Hosting decision

Use one Render Starter Docker web service with its managed TLS endpoint and a 1 GB persistent disk for Data Protection. Use a dedicated Neon PostgreSQL 16 project in the closest available region. ASP.NET Core serves both the Vite build and the API on the same hostname. The image pins Node 24, the .NET 10 SDK, and the supported ASP.NET Core 10 runtime. The runtime runs as the image's non-root app UID and receives shutdown signals directly.

| Option | Estimated monthly cost | Operational tradeoff |
| --- | ---: | --- |
| Render Starter + 1 GB disk + Neon Free | $7.25 within included usage, before tax | Always-on web service, 512 MB RAM and 0.5 CPU. Neon can suspend after five idle minutes and has a 1 GB storage budget, 100 CU-hours monthly and a six-hour restore window. |
| Render Free + Neon Free | $0 within quotas | Web cold starts and no persistent disk on Free. This container requires persistent disk storage. |
| Render Starter + managed Render Postgres | About $13.55 with 1 GB database storage | Consolidated dashboard and external access allowlisting. Render's private PostgreSQL endpoint uses plaintext, so this design would need the external TLS hostname with a restricted allowlist. Paid recovery options vary by plan. |
| Render Starter + Neon paid | $7.25 plus usage | Launch adds longer recovery options. Scale is the option to evaluate for IP allowlisting or private connectivity. |

Render bills separately for applicable usage above workspace allowances. Confirm checkout prices and quotas before authorizing any provisioning. Persistent disks currently restrict a service to one instance, cause a brief interruption on deploy, and have seven days of daily snapshots. Runtime logs and instance metrics are available in Render. Neon supplies database metrics and restore history. Free Neon uses a public TLS endpoint with password-based access. Provider IP restrictions require a supporting plan.

Sources: [Render pricing](https://render.com/pricing), [Docker hosting](https://render.com/hosting/docker), [Compute limits](https://render.com/docs/compute-plans), [Disks](https://render.com/docs/disks), [Render Postgres connectivity](https://render.com/tutorials/postgres-on-render/connection-strings), [Neon pricing](https://neon.com/pricing), [Neon plans](https://neon.com/docs/introduction/plans).

## Configuration

| Setting | Production value | Where |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Image |
| `ProductionDeployment__Enabled` | `true` | Image |
| `ASPNETCORE_HTTP_PORTS` and Render `PORT` | `8080` | Image and dashboard, respectively |
| `AllowedHosts` | Exact public hostname, with no scheme or port | Render environment |
| `ProductionDeployment__HttpsAtIngress` | `true` for Render | Render environment |
| `ProductionDeployment__KeyDirectory` | `/var/lib/diyplanner/keys` | Image and Render disk mount |
| `ProductionDeployment__KeyCertificateBase64` | Base64 of the RSA PKCS#12 certificate and private key | Render secret |
| `ProductionDeployment__KeyCertificatePassword` | Strong PKCS#12 password | Render secret |
| `ConnectionStrings__DefaultConnection` | `Host=<direct-host>;Port=5432;Database=<db>;Username=<runtime-role>;Password=<secret>;SSL Mode=VerifyFull;Maximum Pool Size=15` | Render secret |
| `Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command` | `Warning` | Render environment |

Use Npgsql connection-string quoting when the password contains delimiters. Keep the migration owner credential in a separate password manager. Use the provider's full DNS host for certificate verification. The CA comes from the runtime trust store, with `Root Certificate` available when a private CA is required.

Leave both automatic forwarded-header environment switches unset. Render redirects public HTTP to HTTPS and forwards to the container over its internal network. The app derives the scheme from this configured deployment topology and ignores incoming forwarded headers for scheme, host, and client IP. Enable this mode only where public plaintext is redirected before reaching the service and direct backend access is restricted to trusted infrastructure. Use a dedicated Render workspace or network with only trusted workloads. The alternative mode requires HTTPS directly at Kestrel. [Render web service ingress](https://render.com/docs/web-services), [ASP.NET Core proxy configuration](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).

## Provider setup and first deployment

1. Obtain approval for Render Starter and the persistent disk. Sign in to Render and Neon, enable account MFA where available, and authorize the Render GitHub integration for this repository only.
2. In Neon create a dedicated production project, PostgreSQL 16, and a database named `planner`. Choose a region close to the Render service. Keep the owner login in a password manager. In the Connect dialog select the direct connection hostname. Keep IP allowlisting restricted to approved administrator IPs and Render outbound ranges if a supporting plan is purchased.
3. Run the migration procedure below from a trusted operator machine, then create the runtime role and verify its connection. Confirm the DB is the new production database.
4. In a private working directory with `umask 077`, generate the key-encryption certificate. Use a long random password when OpenSSL prompts. Store the password and certificate in the password manager for recovery. Transfer the single-line base64 representation into the Render secret field, keeping it out of terminal transcripts and shell history.

   ```bash
   umask 077
   openssl req -x509 -newkey rsa:3072 -nodes -days 1095 \
     -subj '/CN=DIY Planner Data Protection' -keyout wrapping.key -out wrapping.crt
   openssl pkcs12 -export -inkey wrapping.key -in wrapping.crt -out wrapping.pfx
   openssl base64 -A -in wrapping.pfx -out wrapping.b64
   ```

   Restrict access to temporary files and remove them after secure transfer and backup. Track the certificate expiry and plan rotation with the old private key available for decryption. The current runtime loads one certificate, so replacing it without preserving a compatible decryptor requires a planned session reset and fresh antiforgery tokens.
5. In Render create a **Web Service**, choose the connected GitHub repository and branch `main`, choose **Docker**, Starter, and the chosen region. Set the Dockerfile path to `./Dockerfile` and leave the Docker command empty. Disable auto-deploy. Set `/health` as the health check. Attach a 1 GB persistent disk at `/var/lib/diyplanner/keys` and populate the settings above. Use the exact assigned Render hostname as `AllowedHosts` before routing traffic. When adding a custom domain, include it in the allowlist if Render sends it on health checks.
6. Verify the attached directory is writable by the image's non-root UID. Startup checks the directory and write access. If the first deployment fails on permissions, arrange disk ownership with Render before proceeding. Keep the runtime non-root and the key directory accessible only to the service. Take an encrypted backup of the wrapping certificate and password separately from the key ring.
7. From the service's **Manual Deploy** menu select **Deploy a specific commit** and enter the full verified main SHA. Confirm the exact main SHA has successful Backend CI and Frontend CI, including the production verification step. Keep automatic deploy off so schema changes and app changes can be ordered.
8. Confirm Render reports the requested SHA as live. Confirm HTTP redirects to HTTPS and the browser validates the certificate. Run the smoke checklist below and attach sanitized results to issue #18. Publish the README URL and v1.0.0 release only after these checks pass.

[Render deploy controls](https://render.com/docs/deploys), [Render health checks](https://render.com/docs/health-checks), [Data Protection key storage and encryption](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0).

## Controlled database migration

Use a trusted checkout of the verified SHA. Generate the reviewed idempotent SQL from the corresponding container and use a dedicated schema owner. One release operator runs migrations at a time. The web process never migrates at startup.

```bash
docker build -t diyplanner-release:<verified-sha> .
release_container=$(docker create diyplanner-release:<verified-sha>)
docker cp "$release_container:/release/migrations.sql" ./migrations.sql
docker rm "$release_container"
psql 'host=<direct-host> dbname=planner user=<migration-owner> sslmode=verify-full' \
  -v ON_ERROR_STOP=1 -f migrations.sql
```

Use a PostgreSQL client configured with trusted roots (for supported libpq versions, `sslrootcert=system`) and an interactive password prompt or a user-only `PGPASSFILE`. Inspect SQL before executing. Check the target host and database, make a backup, and confirm staging succeeded on an empty database. Check `"__EFMigrationsHistory"` afterward. For the initial release expect `20261027215800_InitialIdentityCreate` and `20261201224010_AddProjectPlanningSchema`.

Create the runtime role through the owner’s interactive `psql` session. Use a strong generated password with the `\password` prompt.

```sql
CREATE ROLE planner_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION;
\password planner_app
GRANT CONNECT ON DATABASE planner TO planner_app;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO planner_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO planner_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO planner_app;
REVOKE ALL ON TABLE "__EFMigrationsHistory" FROM planner_app;
```

After migrations that add objects, review the privilege grants for those objects. Validate ordinary queries with the runtime credential and verify that it cannot create schema objects or update EF migration history.

## Smoke tests and operations

- From outside Render verify HTTPS and HTTP redirect, `/health`, `/login`, a nested SPA URL, an emitted static asset, a missing API route returning 404, and `/swagger` returning 404.
- Use two unique synthetic handles. Register, log in, confirm the session and antiforgery cookies have `Secure`, `HttpOnly`, `SameSite=Strict`, path `/`, and no Domain. Confirm an authenticated write without a token is rejected.
- In desktop and mobile viewports, create a synthetic project, add and complete a step, add and update a material and confirm totals, and create project and step links. Confirm the second account cannot read the project. Reload the nested route, delete the synthetic project, and confirm logout revokes the session. No account deletion endpoint is available, so track synthetic handles for future approved cleanup.
- During an approved restart window confirm the preexisting session and antiforgery token survive restart with the same key disk and certificate. Do not retain cookie values in evidence.
- Monitor uptime using `/health`. This is a liveness probe and does not wake Neon continuously. Confirm PostgreSQL connectivity separately with an authenticated check or a manual smoke test. Review latency, 5xx, 429, memory, database capacity and restore headroom. Keep request bodies, tokens, passwords, and connection strings out of logs.
- Login has a five-attempt, 15-minute account lockout and an eight-in-flight credential write cap. The cap is per process and does not impose a per-client quota. Evaluate an edge rate limit for registration and login when a controlled ingress can hold a trusted client IP, and verify the provider hostname cannot bypass it. The app returns generic server errors, uses HSTS and CSP, and serves no production Swagger. Username-only accounts have no recovery or MFA.

## Backup and rollback

Before a migration take a Neon recovery point within the available window and a separately encrypted `pg_dump -Fc` on an approved machine. Record the timestamp, SHA, and completed migrations. Verify recovery periodically by restoring to an isolated Neon branch or database, checking data and runtime role grants, and using synthetic smoke tests. Keep database dumps, disk snapshots and wrapping credentials under separate access controls. [Neon restore](https://neon.com/docs/introduction/branch-restore), [Render disk snapshots](https://render.com/docs/disks#disk-snapshots).

If application behavior regresses and the schema is compatible, select the last known good Render deploy and roll back. Keep the same hostname, disk, and wrapping certificate, then repeat the smoke tests. For incompatible schema changes prefer a forward fix. If database recovery is necessary, stop writes, restore to a separate branch, validate contents, and obtain approval before cutting over or discarding newer writes. Never apply a down migration to production by default. If the key ring is lost, restore a compatible ring and certificate together. Otherwise active cookies and antiforgery tokens become invalid and users must sign in and obtain new tokens.
