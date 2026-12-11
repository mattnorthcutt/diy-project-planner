# Planning API

Planning routes require an authenticated Identity cookie in every environment. Swagger is available in Development. `GET /health` is public.

## Authentication

Use HTTPS and relative URLs from the frontend origin. Registration and login accept JSON with `userName` and `password`. Handles are 3–64 characters using ASCII letters, digits, periods, underscores, or hyphens. Registration passwords contain 15–128 characters.

| Method | Route | Success | Other responses |
| --- | --- | --- | --- |
| GET | `/api/auth/csrf` | 200 with `{"requestToken":"…"}` and an antiforgery cookie when needed | |
| POST | `/api/auth/register` | 201, empty response | 400 invalid request, 409 handle unavailable, 429 credential processing at capacity |
| POST | `/api/auth/login` | 204 and session cookie | 400 invalid request, generic 401 for failed credentials or lockout, 429 credential processing at capacity |
| GET | `/api/auth/me` | 200 with `{"id":"…","userName":"…"}` | 401 without a valid session |
| POST | `/api/auth/logout` | 204 and session cookie removal | 401 without a valid session, 503 if revocation cannot be committed |

The frontend fetches a CSRF token before its first write and sends it as `X-CSRF-TOKEN` on POST, PUT, PATCH, and DELETE. This applies to registration, login, logout, and planning writes. Keep the token in memory and fetch a new one after login or logout because ASP.NET Core binds the token to the current identity. The browser retains and sends the Secure HttpOnly cookies. Registration leaves the caller anonymous. Logout revokes all sessions for that account. A missing or invalid CSRF token produces 400 after any authentication requirement is satisfied.

## Projects

`/api/projects` supports GET and POST. GET accepts `status` and exact `category` filters. `/api/projects/{id}` supports GET, PUT, and DELETE. PATCH `/api/projects/{id}/status` accepts a project status. GET `/api/projects/{id}/summary` returns `project`, `stepProgress`, and `materialTotals` in one response.

## Steps

`/api/projects/{projectId}/steps` supports GET and POST. The list is ordered by position. Item routes add `/{id}` and support GET, PUT, and DELETE. POST and PUT accept a title, optional description, and positive integer position. A position can appear once per project. Occupied positions return 409. Positions can have gaps and moving to a free position leaves other steps in place.

PATCH `/{id}/completion` accepts `{ "isCompleted": true }`. GET `/progress` returns `completed` and `total` counts for the project. An empty project returns zero for both.

## Materials

`/api/projects/{projectId}/materials` supports GET and POST. Item routes add `/{id}` and support GET, PUT, and DELETE. POST and PUT accept name, positive quantity, nonnegative estimated cost, and optional nonnegative actual cost. Both costs are line totals. Quantity supports up to eight integer digits and costs support up to ten. All three fields accept up to two decimal places of precision.

PATCH `/{id}/purchase` accepts `{ "isPurchased": true }`. GET `/totals` returns `estimatedTotal` and `actualTotal` across all material lines. Unknown actual costs are excluded. An empty project returns zero for both.

## Resource links

`/api/projects/{projectId}/resource-links` and `/api/projects/{projectId}/steps/{stepId}/resource-links` support GET and POST. Item routes add `/{id}` and support GET, PUT, and DELETE. POST and PUT accept a nonblank label of up to 200 characters and a well-formed absolute HTTP or HTTPS URL of up to 2,048 characters. The route determines the parent. Item responses contain `id`, `projectId`, `stepId`, `label`, and `url`, with exactly one of the parent IDs populated.

Links are stored as text. The backend does not retrieve their contents. Step deletion removes its links, and project deletion removes both direct links and links associated with its steps.

## Status codes

Successful writes return 201 with a Location header for creates, 200 for updates, and 204 for deletes. Invalid input returns 400. Anonymous planning requests return 401 without a redirect. Missing and cross-account parents or items return 404. The authenticated claim supplies the owner ID, and write DTOs reject ownership fields.
