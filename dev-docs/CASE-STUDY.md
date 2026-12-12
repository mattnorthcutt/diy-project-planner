# DIY Project Planner technical case study

## Problem and requirements

DIY projects can stretch across weeks, leaving steps, purchases and reference links scattered across unrelated tools. The MVP gives each account a private workspace to capture a plan, track progress and compare estimated with actual material costs. Desktop and mobile users need the same workflows and should be able to resume a saved project directly from a deep link.

## Architecture and implementation

The browser uses React 19 and TypeScript for navigation, forms and feedback. Relative API URLs let one ASP.NET Core host serve both the production SPA and JSON endpoints under one origin. Vite produces hashed assets. Kestrel serves the built files and returns the SPA shell for navigation paths. API paths retain HTTP error responses. A multi-stage build separates Node and the SDK from the ASP.NET Core runtime. An explicit SQL artifact separates schema changes from web startup.

The API uses controllers for the HTTP contract and scoped services for queries and updates. Each planning operation resolves the authenticated account through its Identity claim, then scopes the target resource through its owning project. Child routes return 404 for objects outside that scope, including attempts involving mixed parent and child IDs.

## Database design

PostgreSQL stores Identity and planning data. Projects reference the user as owner and own steps and materials. Resource links reference either a project or a step, with a constraint requiring exactly one parent. A unique project-and-position index protects ordered steps when requests race. Material amounts use fixed-precision numeric fields and nullable actual cost, preserving the distinction between unknown cost and zero. Constraints guard required content, valid project statuses, positive quantities and nonnegative costs. See the [ERD in the README](../README.md#database-relationships).

## Security and release decisions

Identity hashes passwords and uses account lockout after failed password attempts. The application issues a one-hour host-only, Secure, HttpOnly, SameSite Strict session cookie. A separate antiforgery cookie pairs with a request token sent in a mutation header. Same-origin requests keep the cookie boundary simple. Stamp validation checks each authenticated request, and logout rotates the stamp so a copied ticket is invalid after logout. Ownership checks remain necessary even after authentication.

The production container adds generic error handling, a constrained Content Security Policy, HSTS, explicit allowed hosts and certificate-encrypted Data Protection keys persisted to a PostgreSQL table through ASP.NET Core's EF integration. The runtime can append and read key rows. The RSA wrapping private key stays in the provider's secret store. It requires PostgreSQL certificate and DNS validation. A restricted runtime database login handles normal data changes and a separate schema owner applies migrations. The Render edge redirects HTTP and terminates HTTPS. The app derives its scheme from the configured ingress topology and avoids trusting arbitrary forwarded headers. See the [deployment runbook](PRODUCTION.md).

## Testing and lessons

PostgreSQL-backed integration tests cover auth, constraint-sensitive paths, ownership boundaries and API writes over real HTTP test infrastructure. Frontend unit tests cover rendering, costs and API behavior. Playwright runs desktop and mobile flows for registration, navigation, planning and logout. Packaging verification adds a reverse proxy and separate PostgreSQL instance, then repeats browser workflows against the actual image.

Several details were easiest to verify at system boundaries. Browser checks distinguish a missing CSRF token from a valid cookie. PostgreSQL tests demonstrate how duplicate positions and parent relationships behave with the real engine. The container replacement check removes the original container and creates a fresh instance with zero mounts. It verifies that a session ticket and an issued CSRF token remain valid using the encrypted database key ring. The SQL release procedure keeps schema expansion sequenced ahead of application promotion.

## Tradeoffs and improvements

Render Free and Neon Free keep hosting at $0 within quotas without a paid disk. They introduce cold starts, a single-instance limit, and shared workspace limits. Persisting keys in PostgreSQL means session recovery follows the database recovery plan. Free database capacity and recovery windows favor a portfolio traffic profile. Per-request stamp validation simplifies revocation and costs a database lookup. An explicit migration operator reduces the risk of concurrent schema changes and requires release coordination.

Potential improvements include account recovery, a monitored edge credential rate limit, project search, data export, and shared projects with an explicit membership model. Track usage before upgrading to a more expensive hosting or database plan.

Development was AI-assisted. GitHub pull requests document implementation and automated checks. The repository's ruleset permits merging without an independent approving review.


## Deployment outcomes

The deployment used a separate schema owner and runtime login. Verification caught a default database TEMPORARY grant through PUBLIC, which was revoked only on the dedicated planner database. The verified client used TLS certificate and hostname checks. The operator also verified Npgsql from the runtime image before launch.

The first Render health check targeted port 10000 while Kestrel listened on 8080. Both port settings were aligned to 10000 through the dashboard. The hostname allowlist required the exact assigned hostname without the URL scheme. These changes kept the verified application commit and the existing HTTPS trust boundary. See the [live demo](https://diy-project-planner.onrender.com) and [runbook](PRODUCTION.md).
