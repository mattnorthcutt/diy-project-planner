# Production deployment runbook

## Hosting decision

Use a Render Free Docker web service in a Hobby workspace and a dedicated Neon Free PostgreSQL 16 project in the closest available region. The Render-provided subdomain serves both the React app and the ASP.NET Core API over managed HTTPS. The non-root container is replaceable. PostgreSQL stores both application records and the Data Protection key ring, with the keys encrypted using an RSA certificate stored separately.

| Service | Included limits and behavior | Expected cost |
| --- | --- | --- |
| Render Hobby + Free web service | 512 MB RAM and 0.1 CPU. The workspace shares 750 running Free instance hours per calendar month and current Hobby includes 5 GB outbound bandwidth. Hobby includes 500 shared Starter build minutes per month. Check the actual allowances shown in Billing, especially for a legacy workspace. The instance spins down after 15 idle minutes and normally takes about a minute to wake. | $0 with no payment method and no paid resources |
| Neon Free | 100 CU-hours and 5 GB monthly egress per project, 1 GB database storage per project, 20 GB aggregate storage, and 10 branches per project. Compute sleeps after five idle minutes. The restore window is up to six hours or 1 GB of changes. The database has no 30-day expiration. | $0 on the Free plan |
| GitHub Actions | The public repository uses standard GitHub-hosted Linux runners, with no production credentials or paid runners. | $0 for these workflows |

Render Free Docker and Neon Free both support sign-up without a card. Use a Render Hobby workspace without a payment method. With a payment method, published public bandwidth overages are $0.15/GB and extra Starter pipeline time is $5 per 1,000 minutes. A pipeline spend cap applies to builds only and is insufficient to prevent bandwidth charges in a workspace with a card. Without a card, bandwidth exhaustion suspends Free services for the rest of the month and exhausted pipeline minutes block new builds while existing artifacts can keep running. Exhausting shared instance hours suspends all Free web services in that workspace until the next calendar month. A Free service with unusually high external traffic can also be suspended by Render. Neon suspends that project's compute for the billing period if its monthly compute or transfer allowance is exhausted. Writes can fail at the storage cap. Free quotas are the spending control; keep the project on Free and avoid prepaid add-ons.

The [ModForgeFS README](https://github.com/mattnorthcutt/ModForgeFS) documents its Render API and Neon database. If ModForge shares the same Render workspace, combine both services' active hours, builds, and outbound traffic. A service continuously awake for a 31-day month uses 744 of 750 hours, leaving six hours for every other Free service in that workspace. The Render account usage and service inventory require signed-in dashboard access and were unavailable during repository preparation. Inspect **Billing → Monthly Included Usage**, workspace plan, payment method and services before provisioning. Use a separate card-free Hobby workspace if the shared workspace has a card or too little headroom and Render offers a card-free setup for that workspace. Skip keep-alive monitoring to retain idle hours. Free service interruptions, short logs/recovery retention, no shell or one-off jobs, and no dedicated database network are acceptable for the portfolio target with the controls below.

Sources: [Render Free limits](https://render.com/docs/free), [Compute plans](https://render.com/docs/compute-plans), [Render pricing](https://render.com/pricing), [Build pipeline](https://render.com/docs/build-pipeline), [Outbound bandwidth](https://render.com/docs/outbound-bandwidth), [Workspaces](https://render.com/docs/team-members), [Render Docker and no-card signup](https://render.com/hosting/docker), [Neon Free limits and suspension](https://neon.com/docs/introduction/plans), [Neon pricing](https://neon.com/pricing), [GitHub Actions billing](https://docs.github.com/en/actions/concepts/billing-and-usage).

### If a card-free Render workspace is unavailable

Koyeb Free can run a Docker web service at similar CPU and RAM limits and sleeps after one idle hour. Koyeb requires card verification, so it does not provide the chosen card-free spending control. Standard Google Cloud Run requires a billing account and bills over free allowances. Google Cloud Starter Tier can pause at fixed free quotas without a billing account for eligible personal accounts, but uses a managed AI Studio deployment path. Eligibility and compatibility with this existing .NET Dockerfile and secret workflow are unverified. [Koyeb free instances](https://www.koyeb.com/docs/reference/instances), [Koyeb billing requirements](https://www.koyeb.com/docs/faqs/pricing), [Cloud Run pricing](https://cloud.google.com/run/pricing), [Google Cloud Starter Tier](https://docs.cloud.google.com/docs/starter-tier).

## Configuration

| Setting | Production value | Where |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Image |
| `ProductionDeployment__Enabled` | `true` | Image |
| `PORT` | `10000` | Render environment |
| `ASPNETCORE_HTTP_PORTS` | `10000` | Render environment, overriding the image default of `8080` |
| `AllowedHosts` | Exact public hostname, with no scheme or port | Render environment |
| `ProductionDeployment__HttpsAtIngress` | `true` for Render | Render environment |
| `ProductionDeployment__KeyCertificateBase64` | Base64 of the RSA PKCS#12 certificate and private key | Render secret |
| `ProductionDeployment__KeyCertificatePassword` | Strong PKCS#12 password | Render secret |
| `ProductionDeployment__PreviousKeyCertificateBase64` and `ProductionDeployment__PreviousKeyCertificatePassword` | Optional previous certificate and password during rotation; supply together | Render secrets |
| `ConnectionStrings__DefaultConnection` | `Host=<direct-host>;Port=5432;Database=<db>;Username=<runtime-role>;Password=<secret>;SSL Mode=VerifyFull;GSS Encryption Mode=Disable;Maximum Pool Size=10` | Render secret |
| `Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command` | `Warning` | Render environment |

Use Npgsql connection-string quoting when the password contains delimiters. Keep the migration owner credential in a separate password manager. Use the provider's full DNS host for certificate verification. The CA comes from the runtime trust store, with `Root Certificate` available when a private CA is required.

Leave both automatic forwarded-header environment switches unset. Render redirects public HTTP to HTTPS and forwards to the container over its internal network. The app derives the scheme from this configured deployment topology and ignores incoming forwarded headers for scheme, host, and client IP. Enable this mode only where public plaintext is redirected before reaching the service and direct backend access is restricted to trusted infrastructure. Use a dedicated Render workspace or network with only trusted workloads. The alternative mode requires HTTPS directly at Kestrel. [Render web service ingress](https://render.com/docs/web-services), [ASP.NET Core proxy configuration](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).

## Provider setup and first deployment

1. Sign in to Render and Neon, enable account MFA where available, and authorize the Render GitHub integration for this repository only. Verify Render Hobby pricing, shared usage and the absence of a payment method. Keep Neon on Free. Stop at any prompt that requires adding a payment method or choosing billable resources.
2. In Neon create a dedicated Free project, PostgreSQL 16, and a database named `planner`. Choose a region close to the Render service. Keep the owner login in a password manager. In the Connect dialog select the direct connection hostname. Neon Free uses a public endpoint and does not include IP allowlisting. Use verified TLS and separate high-entropy credentials for the runtime and the schema owner.
3. Run the migration procedure below from a trusted operator machine, then create the runtime role and verify its connection. Confirm the DB is the new production database.
4. In a private working directory with `umask 077`, generate the key-encryption certificate. Use a long random password when OpenSSL prompts. Store the password and certificate in the password manager for recovery. Transfer the single-line base64 representation into the Render secret field, keeping it out of terminal transcripts and shell history.

   ```bash
   umask 077
   openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 \
     -aes-256-cbc -out wrapping.key
   openssl req -new -x509 -key wrapping.key -sha256 -days 1095 \
     -subj '/CN=DIY Planner Data Protection' -out wrapping.crt
   openssl pkcs12 -export -inkey wrapping.key -in wrapping.crt -out wrapping.pfx
   ```

   Keep the encrypted PKCS#12 in a secure backup and the export password in a password manager stored separately. Record the public certificate SHA-256 fingerprint and expiry. Reopen the backup using the hidden password prompt and compare its public fingerprint with the original. Base64 encodes the password-protected PKCS#12 and must still be treated as secret. Transfer it directly to Render through a trusted private clipboard or equivalent and clear it afterward. Restrict access to temporary files and remove them after secure transfer and backup. Track certificate expiry. For planned rotation, configure the new certificate as current and the former certificate as previous in the same deploy. New keys are wrapped by the current certificate. Retain backups of each wrapping certificate with matching database backups for recovery. Keep the previous certificate available while the current ring still needs it. Verify a session and CSRF token across the rotation before removing the previous secret. For a compromise, rotate credentials, revoke affected sessions and keys through an approved incident procedure, and require users to sign in again.
5. In Render choose **New → Web Service**, connect the GitHub repository and branch `main`, select **Docker**, the **Free** instance plan, and the chosen region. Use `./Dockerfile`, leave the Docker command unset, and use Standard pipeline. Set both `PORT` and `ASPNETCORE_HTTP_PORTS` to `10000`, `/health` as the health check, and the assigned `onrender.com` hostname as `AllowedHosts`. Add the runtime and wrapping secrets before deployment. Use the provider subdomain, skip paid add-ons, and leave the filesystem ephemeral.
6. Set Auto-Deploy to **Off** so migrations and deployment can be ordered explicitly. Render can perform an initial deploy during service creation, so start creation only after the current main SHA and database migrations are verified. For subsequent releases use **Manual Deploy → Deploy a specific commit** and enter the full verified main SHA. Confirm successful Backend CI and Frontend CI on that SHA, including production verification.
7. Confirm Render reports the requested SHA as live. Confirm the service type is Free. Run the smoke checklist on the real HTTPS endpoint and record results on #18. After confirming cold wake and session continuity, add the README live link and publish v1.0.0. A public endpoint and provider-specific resource usage still require live verification.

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

Use a PostgreSQL client configured with trusted roots (for supported libpq versions, `sslrootcert=system`) and an interactive password prompt or a user-only `PGPASSFILE`. Inspect SQL before executing. Check the target host and database, make a backup, and confirm staging succeeded on an empty database. Check `"__EFMigrationsHistory"` afterward. For the initial release expect `20261027215800_InitialIdentityCreate`, `20261201224010_AddProjectPlanningSchema`, and `20261211035817_StoreDataProtectionKeys`.

If `sslrootcert=system` fails in the Docker client but Ubuntu trusts the direct Neon endpoint, mount the trusted Ubuntu CA bundle read-only. Use the Neon production branch's direct hostname and enter the password only at the hidden prompt.

```bash
read -r -p 'Neon direct hostname: ' neon_host
docker run --rm -it \
  -v /etc/ssl/certs/ca-certificates.crt:/tmp/ubuntu-ca.crt:ro \
  postgres:17 psql -X -W \
  "host=$neon_host port=5432 dbname=planner user=planner_owner sslmode=verify-full sslrootcert=/tmp/ubuntu-ca.crt gssencmode=disable channel_binding=require connect_timeout=30"
```

Confirm the client TLS session with `\conninfo`. Neon terminates client TLS at its proxy, including for direct endpoints. The backend's `pg_stat_ssl` describes its own connection and cannot establish whether the client-to-proxy leg used TLS.

Before deploying to Render, independently test the exact production image against the direct Neon hostname with the restricted runtime role, `SSL Mode=VerifyFull`, and `GSS Encryption Mode=Disable`. Run it locally with loopback-only ingress and verify a database-backed operation through Npgsql. A health response alone does not exercise PostgreSQL. The Docker `psql` CA mount does not carry over to the app image. If Npgsql rejects the certificate, verify its trust chain and the image CA store and repeat with verified TLS before deploying.

Create the runtime role through the owner’s interactive `psql` session. Keep it `NOLOGIN` while preparing the schema and grants. Neon currently rejects the SCRAM verifier sent by `psql \password`. Its documented bootstrap uses a disposable initial password on the SQL-created role, followed by a reset of that same role through the Neon Console or API before enabling LOGIN. The initial value can appear in query history. Use that documented bootstrap only if the operator explicitly accepts a disposable value in provider query history. For a strict no-credential-logging deployment, pause and obtain a supported first-password procedure with logging assurances from Neon before setting a password. Store only the replacement credential in the password manager and Render secrets. [Neon SQL role and password rules](https://neon.com/docs/manage/roles).

```sql
CREATE ROLE planner_app NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;

```

Once the migrations have committed, run these grants in a separate owner transaction in the dedicated `planner` database. In interactive psql, run `BEGIN;` separately and verify that the default prompt gains `*` before running the grants. Review the effective ACLs before committing, then repeat the checks from a second owner session to confirm the committed state. The current app uses Identity user records and reads user claims. It does not use Identity roles, external logins, or token storage. The key ID is a PostgreSQL identity column, so the runtime does not need a direct sequence grant.

```sql
REVOKE CONNECT, TEMPORARY ON DATABASE planner FROM PUBLIC;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT CONNECT ON DATABASE planner TO planner_app;
GRANT USAGE ON SCHEMA public TO planner_app;
GRANT SELECT, INSERT, UPDATE ON public."AspNetUsers" TO planner_app;
GRANT SELECT ON public."AspNetUserClaims" TO planner_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON public."Projects", public."Steps", public."Materials", public."ResourceLinks" TO planner_app;
GRANT SELECT, INSERT ON public."DataProtectionKeys" TO planner_app;
```

Verify that `planner_app` remains `NOLOGIN`, can connect once enabled, can use the `public` schema, and has no database CREATE, TEMPORARY, or schema CREATE privileges. Check CREATE and TEMPORARY separately. Verify the explicit table matrix above and confirm the other Identity tables and migration history have no runtime grants. Treat access to the key table as privileged even though the payload is encrypted. After password bootstrap and rotation, enable LOGIN as the owner with `ALTER ROLE planner_app LOGIN;` and verify the new credential.

### Deployment checkpoint

The operator verified the direct Neon connection as `planner_owner` and created `planner_app` with SQL. It remains disabled and has no Neon administrator membership. The three reviewed migrations from `9225a18` committed as `planner_owner`. Verification found 13 owner-owned tables, 12 check constraints, 11 foreign keys, 13 primary keys and 26 valid indexes, including 16 unique indexes. The first grant check found an effective database DDL privilege. A second owner session confirmed the runtime table grants were not visible and separated the database privileges: CREATE was false, while TEMPORARY came from PUBLIC. The database ACL showed separate grants to the owner and Neon administrator, and the runtime had no role memberships. Reapply the grants in a confirmed transaction and revoke CONNECT and TEMPORARY from PUBLIC on the dedicated planner database. The direct owner and Neon administrator grants stay in place. The operator reapplied the grants in a confirmed transaction, checked the complete matrix before committing, then independently confirmed it from a second owner session. Effective database CREATE and TEMPORARY are both false, every extra table privilege is false, and the runtime remains NOLOGIN. The operator authorized a one-time exception for a locally generated, disposable first-password value because Neon requires password-bearing SQL before its Console can rotate a passwordless SQL-created role. Keep the role NOLOGIN during initialization and immediate Console rotation. The disposable value may appear in provider query history and is never used to authenticate. Protect the final Console-generated password in the password manager and verify rotation, role attributes, memberships, and committed grants before enabling login. Stop on any failure or uncertain outcome. The production-image TLS check remains pending.


Initial bootstrap pastes produced no SQL command tag, and the Console reported that the role had no password to rotate. Those attempts remain unverified. Individual diagnostics confirmed visible output, the correct owner and database, and NOLOGIN. The local generation probe initially treated escaped shell variable syntax literally. Unescaped shell expansion produced 64 hexadecimal characters with shell exit code 0. For the controlled attempt, enter each command separately, check the length without printing the value, require the ALTER ROLE command tag and SQLSTATE 00000, clear the local variable, and immediately rotate through the existing role in the Console. Stop on any uncertain result.

The operator reported an unexpected server connection termination during the first controlled initialization. The owner client reconnected over TLS 1.3. The subsequent initialization returned ALTER ROLE and SQLSTATE 00000, the local bootstrap variable was cleared, and Neon Console confirmed rotation. A catalog check confirmed the runtime remained NOLOGIN. Reverify the committed privileges before enabling login. Runtime authentication and the production image’s TLS check remain pending.

Step 6B passed. The operator reverified role attributes, zero memberships, and the committed database, schema, and table privileges. After enabling LOGIN, the restricted role authenticated over verified client TLS with the rotated credential. Permitted reads succeeded and the migration history read failed with SQLSTATE 42501. This verified psql, independently of the production image trust check, which remains pending.


The operator confirmed Step 7: the RSA wrapping certificate was generated, the export password was stored securely, the encrypted PKCS#12 backup was verified, and the production-image Npgsql VerifyFull probe succeeded against Neon using the restricted runtime role. The application is deployed on the Render-provided HTTPS subdomain.

The first fully configured Render deploy reported an internal health check at port 10000 while Kestrel logged a listener on port 8080. The image sets ASPNETCORE_HTTP_PORTS=8080, and Kestrel does not automatically follow Render’s PORT. Align both variables to 10000 in the DIY Project Planner service’s Environment page, save without deploying, and manually deploy the same verified SHA. Keep the exact hostname, HTTPS ingress and /health path. Confirm Kestrel listens on 10000, Render declares the commit live and public HTTPS /health returns 200. On the live service, aligning both ports to 10000 corrected the listener mismatch.

Render subsequently confirmed Kestrel listening on port 10000 but continued waiting for the HTTP probe. Render documents that the probe sets Host to a verified custom domain when one exists, otherwise the service subdomain. Local tests on the release image gave 200 with ingress mode enabled for both the exact service hostname and its port-qualified form. An unlisted host returned 400. With ingress mode off, the exact host returned 400 even with X-Forwarded-Proto: https. The anonymous GET /health requires no database operation. Verify the new service’s effective port pair, exact AllowedHosts, ingress setting, and health path. If the probe still fails, temporarily enable logging for Microsoft.AspNetCore.Hosting.Diagnostics at Information and Microsoft.AspNetCore.HostFiltering at Debug on the same SHA. Use the logged request host and status to distinguish filtering, ingress rejection and a probe that never reached the app. Remove temporary diagnostic logging after collecting evidence. The operator removed the URL scheme from AllowedHosts and confirmed the corrected deployment went live.

`20261211035817_StoreDataProtectionKeys` adds a table and leaves existing application data intact. The first application use creates a Data Protection key as needed. A prior filesystem key ring is not copied by the migration. For an existing live disk-backed service, plan a separately approved key migration or a scheduled session reset before switching. This project had no verified prior public instance.

## Live deployment record

The application is live at [DIY Project Planner](https://diy-project-planner.onrender.com). The running application commit is `9225a18eded612b076c603bfa9b2d96bb43bd253`. Subsequent documentation changes can merge while that verified build stays deployed.

The operator checked the signed-in dashboards and confirmed Render Free, Neon Free, no persistent disk, Auto-Deploy Off, and removal of both temporary diagnostic logging variables. The previously exposed deploy hook was regenerated. Keep the replacement hook private and use the dashboard to promote future verified SHAs. [Render deploy hook rotation](https://render.com/docs/deploy-hooks#triggering-a-deploy)

The operator completed a manual demo. Separate live automated checks verified the public HTTPS certificate, HTTP redirect, liveness, SPA deep links, protected API responses, and security headers. Both responsive browser workflows passed with synthetic users and deleted their project data. See the release handoff for restart verification and remaining limitations.

## Smoke tests and operations

- From outside Render verify HTTPS and HTTP redirect, `/health`, `/login`, a nested SPA URL, an emitted static asset, a missing API route returning 404, and `/swagger` returning 404.
- Use two unique synthetic handles. Register, log in, confirm the session and antiforgery cookies have `Secure`, `HttpOnly`, `SameSite=Strict`, path `/`, and no Domain. Confirm an authenticated write without a token is rejected.
- In desktop and mobile viewports, create a synthetic project, add and complete a step, add and update a material and confirm totals, and create project and step links. Confirm the second account cannot read the project. Reload the nested route, delete the synthetic project, and confirm logout revokes the session. No account deletion endpoint is available, so track synthetic handles for future approved cleanup.
- During an approved redeploy window confirm the preexisting session and antiforgery token survive container replacement with the same key database, application name, and wrapping certificate. Do not retain cookie values in evidence.
- Use `/health` as a liveness check. Avoid external frequent polling that prevents Render spin-down. Confirm PostgreSQL connectivity separately with an authenticated check or a manual smoke test. Review latency, 5xx, 429, memory, database capacity and restore headroom. Keep request bodies, tokens, passwords, and connection strings out of logs.
- Login has a five-attempt, 15-minute account lockout and an eight-in-flight credential write cap. The cap is per process and does not impose a per-client quota. Evaluate an edge rate limit for registration and login when a controlled ingress can hold a trusted client IP, and verify the provider hostname cannot bypass it. The app returns generic server errors, uses HSTS and CSP, and serves no production Swagger. Username-only accounts have no recovery or MFA.

## Backup and rollback

Before a migration take a Neon recovery point within the available window and a separately encrypted `pg_dump -Fc` on an approved machine. Record the timestamp, SHA, and completed migrations. Verify recovery periodically by restoring to an isolated Neon branch or database, checking data and runtime role grants, and using synthetic smoke tests. The dump includes encrypted Data Protection rows. Store wrapping credentials separately under restricted access, and verify both can be recovered. Export before hitting compute or transfer limits, since a suspended compute also blocks dumps. [Neon restore](https://neon.com/docs/introduction/branch-restore).

If application behavior regresses and the schema is compatible, select the last known good Render deploy and roll back. Roll back to a verified build that also uses the PostgreSQL key store and keep the hostname and wrapping certificate. The prior disk-backed build requires a disk and cannot be rolled back to on Render Free. Use a forward fix when there is no compatible known-good build. Repeat the smoke tests. For incompatible schema changes prefer a forward fix. If database recovery is necessary, stop writes, restore to a separate branch, validate contents, and obtain approval before cutting over or discarding newer writes. Never apply a down migration to production by default. If the key ring is lost, restore a compatible ring and certificate together. Otherwise active cookies and antiforgery tokens become invalid and users must sign in and obtain new tokens.
