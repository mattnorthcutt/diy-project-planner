# Portfolio materials

## Portfolio description

DIY Project Planner is a full-stack web app for managing hands-on projects. It brings ordered steps, material budgets, and reference links together in a private workspace that works on desktop and mobile. It uses React, TypeScript, ASP.NET Core Identity, and PostgreSQL. [Open the live demo](https://diy-project-planner.onrender.com).

## Resume bullets

- Built an AI-assisted React and ASP.NET Core project planner with private accounts, ordered steps, purchase tracking, and estimated versus actual material costs.
- Implemented owner-scoped PostgreSQL APIs with test coverage for cross-account access, CSRF, duplicate step positions, and session revocation.
- Packaged the SPA and API in one non-root Docker image and deployed to Render and Neon free tiers. Verified releases with PostgreSQL integration tests, responsive browser tests, and container replacement checks.

## LinkedIn project description

I built and deployed DIY Project Planner with AI assistance as a portfolio project. The app keeps DIY plans, materials, costs, and project or step links together in a responsive workspace. I worked through owner-scoped API design, PostgreSQL constraints, cookie sessions and antiforgery, and a same-origin Docker deployment with encrypted Data Protection keys in PostgreSQL. The repository includes test evidence, a deployment runbook, and a technical case study.

## Short demonstration script

1. Sign in with a dedicated synthetic demo account and open the dashboard.
2. Open a sample project. Complete a step and show the progress update.
3. Mark a material purchased and record an actual cost. Compare the summary with the estimate.
4. Show a project reference and a step-specific reference.
5. Switch to a mobile viewport, refresh the workspace URL, and sign out.

## Two-minute technical walkthrough

- **0:00–0:25** Explain the problem and show the project workspace. Follow one action from React through its typed HTTP client into a controller.
- **0:25–0:55** Trace the authenticated user ID into an owner-scoped EF query. Describe cookie and CSRF protections and how logout invalidates a copied ticket.
- **0:55–1:20** Show the database ERD. Explain unique step positions, the exactly-one-parent constraint, and nullable actual cost.
- **1:20–1:45** Walk through same-origin hosting, the explicit migration step, and the certificate-encrypted database key ring.
- **1:45–2:00** Describe a port or hostname diagnosis and how integration and browser tests worked together. Identify one improvement you would implement independently.

## Engineering challenges

- Returning 404 consistently for objects outside the current account, including mismatched nested identifiers.
- Resolving duplicate positions through both an API response and a database unique index.
- Representing unknown and zero actual material costs separately.
- Preserving Secure cookie sessions and CSRF state across disposable containers.
- Separating migration-owner credentials from the runtime role and verifying inherited database permissions.
- Diagnosing TLS trust separately in psql and the runtime image.
- Aligning Render's internal probe port with Kestrel and checking an exact host at the application boundary.

## Screenshot selection

Use the [desktop dashboard](assets/frontend/desktop-dashboard.png) as the overview, the [desktop materials view](assets/frontend/desktop-materials.png) for the estimated/actual workflow, and [mobile workspace](assets/frontend/mobile-workspace.png) to show responsive design. The [desktop steps view](assets/frontend/desktop-steps.png) works well in the case study. These screenshots use synthetic planning data.
