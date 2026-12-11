# React frontend

The dashboard and Projects page use one filtered project collection request per view. Project workspace totals come from the existing summary route. Child mutations invalidate the active collection and summary by project ID. Project and step links use distinct API paths. The materials form treats cost as a line total, displays a blank actual cost as unknown, and preserves actual zero. The difference uses recorded actual cost minus the full estimate. Step position edits target a free positive position. Bulk reordering is a future enhancement in #20.

| Location | Responsibility |
| --- | --- |
| `frontend/src/main.tsx` | Route tree, protected layout, and query retry policy |
| `frontend/src/api/` | Typed wire contracts, request cancellation, CSRF, and normalized failures |
| `frontend/src/features/auth.tsx` | Session bootstrap, authentication forms, protection, and logout |
| `frontend/src/features/projects.tsx` | Project list, filters, and editors |
| `frontend/src/features/workspace.tsx` | Summary, overview, and project section navigation |
| `frontend/src/features/collections.tsx` | Steps, materials, and both scopes of resource links |
| `frontend/src/components/` | Layout, controls, accessible dialogs, and query feedback |
| `frontend/src/style.css` | Tailwind theme tokens and responsive shared styles |
| `frontend/e2e/` | Browser workflows against real HTTPS and disposable PostgreSQL |

## Develop locally

Use Node 24 from `frontend/.node-version` and the SDK in `global.json`. Start PostgreSQL, configure the development environment, and apply migrations as described in the README. Set up a locally trusted localhost certificate with a SAN of `localhost`, for example with `mkcert`. Use absolute paths to the generated leaf certificate and private key, and use the issuing CA certificate for Node trust.

```bash
export DIYPLANNER_HTTPS_CERT=/path/to/localhost.pem
export DIYPLANNER_HTTPS_KEY=/path/to/localhost-key.pem
export NODE_EXTRA_CA_CERTS=/path/to/issuing-ca.pem
export Kestrel__Certificates__Default__Path="$DIYPLANNER_HTTPS_CERT"
export Kestrel__Certificates__Default__KeyPath="$DIYPLANNER_HTTPS_KEY"

dotnet run --project backend/DiyPlanner.Api --launch-profile https
# In another shell with the same certificate environment:
npm --prefix frontend ci
npm --prefix frontend run dev
```

Open `https://localhost:5173`. Vite verifies the API certificate and proxies relative `/api` requests to `https://localhost:7209`. The browser holds both Secure HttpOnly cookies. The API client keeps the request token in memory, refreshes it on session changes, and clears planning queries when the session ends.

## Verify

```bash
npm --prefix frontend run typecheck
npm --prefix frontend run lint
npm --prefix frontend test
npm --prefix frontend run build
(cd frontend && npx playwright install --with-deps chromium)
bash frontend/scripts/e2e.sh
```

The browser harness starts fresh PostgreSQL, applies existing migrations, creates a temporary TLS certificate, and runs the API in Production and Vite on loopback. The Playwright browser accepts the temporary certificate for this disposable run. The proxy still verifies its upstream. The harness cleans up the servers, certificate, and database container. To capture synthetic screenshots, set `DIYPLANNER_SCREENSHOTS` to an absolute directory before running the harness.

## Release architecture

Serve `frontend/dist` from the public HTTPS origin. Route `/api/*` and optionally `/health` to ASP.NET Core and send frontend routes to `index.html`. Keep the API behind trusted proxy configuration or verified HTTPS upstream, preserve the CSRF header and cookies, and configure persistent shared Data Protection keys. Configure private TLS PostgreSQL connectivity, managed secrets, backups, explicit migrations, verification at the public ingress, and abuse controls before launch. There is no deployment workflow or paid infrastructure associated with this milestone.

## Screenshots

| View | Desktop | Mobile |
| --- | --- | --- |
| Login | [Desktop](assets/frontend/desktop-login.png) | [Mobile](assets/frontend/mobile-login.png) |
| Registration | [Desktop](assets/frontend/desktop-registration.png) | [Mobile](assets/frontend/mobile-registration.png) |
| Dashboard | [Desktop](assets/frontend/desktop-dashboard.png) | [Mobile](assets/frontend/mobile-dashboard.png) |
| Workspace | [Desktop](assets/frontend/desktop-workspace.png) | [Mobile](assets/frontend/mobile-workspace.png) |
| Steps | [Desktop](assets/frontend/desktop-steps.png) | [Mobile](assets/frontend/mobile-steps.png) |
| Materials | [Desktop](assets/frontend/desktop-materials.png) | [Mobile](assets/frontend/mobile-materials.png) |
| Resources | [Desktop](assets/frontend/desktop-resources.png) | [Mobile](assets/frontend/mobile-resources.png) |
