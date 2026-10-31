<!-- Last updated: 2026-10-30 -->
<!-- Last change: Clarified implemented foundation versus planned product requirements -->

# DIY Project Planner - Product Requirements Document

## Implementation Status

Roadmap Steps 1–3 are complete: the .NET 8 API skeleton, health endpoint, Swagger, Docker-hosted PostgreSQL, EF Core/Npgsql configuration, applied Identity migration, Identity Core services, and development-only seeded user with `ICurrentUser`. Six unit tests cover current-user resolution and environment guards.

The requirements and success criteria below describe the target product. Project CRUD, steps, materials, resource links, ownership filtering, React, login/authentication, CI, and deployment remain unimplemented. AI features are also unimplemented and are not part of the current requirements or roadmap. The seeded user has no password and is available only in Development.

## Problem Statement
Real-world DIY and personal projects (home improvement, car maintenance, PC builds, repairs, crafts) tend to get spread across notes, browser tabs, shopping lists, and memory. When work is paused for a few days or weeks, it becomes hard to remember what was already done, what comes next, what materials are still needed, and what the project is going to cost.

This app gives users one organized place to plan a project before starting it, track progress between work sessions, and clearly see what is finished, what remains, and what it costs.

## Target Users
Individuals working on hands-on personal projects (home improvement, car maintenance, PC builds/upgrades, repairs, crafts, and similar). Initially built for personal use as a portfolio project, but the system is designed for multiple independent user accounts, each managing their own set of projects.

## Core Requirements
1. **Project management**: create, edit, delete, and view projects, each with a name, description, category, and status (e.g., Not Started, In Progress, On Hold, Completed).
2. **Ordered steps**: add, edit, delete, and reorder steps within a project; mark each step complete or incomplete.
3. **Materials & cost tracking**: add materials to a project, each with a name, quantity, estimated cost, and actual cost; view aggregated estimated vs. actual cost totals per project, and see which materials are marked purchased vs. not yet purchased.
4. **Resource links**: attach links (label + URL) at the project level (general resources like tutorials, manuals, shopping pages) and at the individual step level (resources specific to completing that step).
5. **Progress visibility**: see step-completion progress (e.g., "3 of 7 steps done"), always derived from completed vs. total steps rather than manually set, alongside the project's overall status.
6. **Multi-user data ownership**: every project belongs to exactly one user. The data model enforces this ownership from the start, even before login is implemented.
7. **Authentication (later phase)**: registration and login via ASP.NET Core Identity, after which all data access is scoped to the authenticated user.
8. **Project discovery**: search projects by name, and filter the project list by category and by status; advanced/full-text search is not required for v1.

## Technical Stack

### Stack Decisions
- **Frontend: React (SPA)** — chosen by the developer; a good fit for an interactive, single-page planning UI.
- **Backend: ASP.NET Core Web API (C#/.NET)** — chosen by the developer; strongly-typed API layer with a mature ecosystem for service-layer architecture.
- **Database: PostgreSQL** — chosen by the developer; a solid relational store for the project/step/material/link relationships described below.
- **ORM: Entity Framework Core** — chosen by the developer; integrates directly with ASP.NET Core and PostgreSQL.
- **Authentication: ASP.NET Core Identity** — deferred to a later phase (see Scope), but the schema is designed up front so it drops in without a data model rework.
- **Testing: xUnit** — chosen by the developer for backend service/API test coverage.
- **Containerization: Docker** — used for local development (API + Postgres, and eventually the frontend).
- **Deployment: Render (planned)** — selected in the architecture document for the API, static frontend, and managed PostgreSQL; deployment is not yet implemented.

### Data Model Notes
- `Project` belongs to a `User` (owner) and has a `Category` and a `Status`.
- `Step` belongs to a `Project`, has an explicit order/position and a completion flag.
- `Material` belongs to a `Project`, has a `Name`, `Quantity`, `EstimatedCost`, `ActualCost`, and an `IsPurchased` flag.
- `ResourceLink` can belong to either a `Project` or a `Step` (label + URL), supporting both general project resources and step-specific resources.
- Per-user ownership is enforced from the start so every project is associated with exactly one user; the specific implementation (e.g., foreign keys, handling of a default/seeded user before Identity ships) is left to the architecture document.

## Scope

### In Scope (v1)
- Full CRUD for projects, steps, materials, and resource links.
- Step reordering and completion toggling.
- Materials tracked with name, quantity, estimated cost, actual cost, and purchased status; costs aggregated to project-level estimated vs. actual totals.
- Project category and status fields.
- Project discovery: search by name; filter by category and by status. Basic sorting of the project list is optional and can be added later if the architecture calls for it.
- Data model designed for per-user data isolation from the start (implementation mechanism to be finalized in the architecture document).
- Dockerized local development environment.
- xUnit test coverage for backend service/API logic (e.g., step ordering, cost aggregation, ownership rules).
- Public deployment of the MVP once it is stable.

### Out of Scope (future)
- Authentication & authorization (ASP.NET Core Identity) — planned as the next phase immediately after the core MVP, not part of the initial build.
- Multi-user collaboration or sharing on a single project.
- File or photo uploads/attachments.
- Notifications or reminders.
- Native mobile app.
- Advanced or full-text search across projects.
- Offline support.

## Success Criteria
- A project can be created end-to-end: add ordered steps, mark steps complete, and see progress update automatically as a derived value (not manually editable).
- Materials can be added with a name, quantity, estimated cost, and actual cost; the project shows accurate aggregated estimated-vs-actual totals, and purchased vs. not-yet-purchased materials are clearly distinguishable.
- Resource links can be attached at both the project and step level and opened from the UI.
- Projects can be found by searching on name and by filtering on category and status, with correct results returned for each.
- The data model isolates each user's projects, steps, materials, and links by ownership, verified even before a login UI exists.
- The full stack runs locally via Docker (API + PostgreSQL, and frontend).
- The backend has meaningful xUnit coverage for core business logic, not just basic CRUD.
- The MVP is deployed and publicly reachable via a live URL.

## Learning Goals
- Design a relational data model with ownership constraints (User → Projects → Steps/Materials/Links) using EF Core.
- Practice service-layer architecture in ASP.NET Core Web API (separating controllers, services, and data access).
- Write meaningful xUnit tests for business logic (ordering, cost aggregation, ownership rules), not just CRUD endpoints.
- Containerize a full-stack app with Docker for local development.
- Implement authentication and authorization with ASP.NET Core Identity as a discrete follow-up phase.
- Deploy a full-stack .NET + React application to a public cloud host.
