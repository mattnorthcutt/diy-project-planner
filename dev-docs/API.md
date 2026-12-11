# Planning API

Planning routes are available in Development with the seeded user. Other environments expose only the health controller until real authentication is implemented. Swagger is available in Development.

## Projects

`/api/projects` supports GET and POST. GET accepts `status` and exact `category` filters. `/api/projects/{id}` supports GET, PUT, and DELETE. PATCH `/api/projects/{id}/status` accepts a project status.

## Steps

`/api/projects/{projectId}/steps` supports GET and POST. The list is ordered by position. Item routes add `/{id}` and support GET, PUT, and DELETE. POST and PUT accept a title, optional description, and positive integer position. A position can appear once per project. Occupied positions return 409. Positions can have gaps and moving to a free position leaves other steps in place.

PATCH `/{id}/completion` accepts `{ "isCompleted": true }`. GET `/progress` returns `completed` and `total` counts for the project. An empty project returns zero for both.

## Materials

`/api/projects/{projectId}/materials` supports GET and POST. Item routes add `/{id}` and support GET, PUT, and DELETE. POST and PUT accept name, positive quantity, nonnegative estimated cost, and optional nonnegative actual cost. Both costs are line totals. Quantity supports up to eight integer digits and costs support up to ten. All three fields accept up to two decimal places of precision.

PATCH `/{id}/purchase` accepts `{ "isPurchased": true }`. GET `/totals` returns `estimatedTotal` and `actualTotal` across all material lines. Unknown actual costs are excluded. An empty project returns zero for both.

## Status codes

Successful writes return 201 with a Location header for creates, 200 for updates, and 204 for deletes. Invalid input returns 400. A missing or inaccessible parent or item returns 404.
