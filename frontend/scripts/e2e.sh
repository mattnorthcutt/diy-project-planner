#!/usr/bin/env bash
set -euo pipefail

frontend_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
repo=$(dirname "$frontend_dir")
staging=$(mktemp -d)
api_pid=
vite_pid=
container=
cleanup() {
  if [[ -n "$vite_pid" ]]; then kill "$vite_pid" 2>/dev/null || true; fi
  if [[ -n "$api_pid" ]]; then kill "$api_pid" 2>/dev/null || true; fi
  if [[ -n "$container" ]]; then docker stop "$container" >/dev/null || true; fi
  rm -rf -- "$staging"
}
trap cleanup EXIT
container=$(docker run --rm -d -e POSTGRES_HOST_AUTH_METHOD=trust -p 127.0.0.1::5432 postgres:16)
port=$(docker port "$container" 5432/tcp | cut -d: -f2)
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=$port;Username=postgres;Database=postgres"
for attempt in {1..40}; do
  if docker exec "$container" pg_isready -h localhost -U postgres >/dev/null; then break; fi
  sleep 1
done
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj /CN=localhost -addext subjectAltName=DNS:localhost \
  -keyout "$staging/key.pem" -out "$staging/cert.pem" 2>/dev/null
export DIYPLANNER_HTTPS_CERT="$staging/cert.pem"
export DIYPLANNER_HTTPS_KEY="$staging/key.pem"
export NODE_EXTRA_CA_CERTS="$DIYPLANNER_HTTPS_CERT"
export ASPNETCORE_ENVIRONMENT=Production
export ASPNETCORE_URLS=https://localhost:7209
export Kestrel__Certificates__Default__Path="$DIYPLANNER_HTTPS_CERT"
export Kestrel__Certificates__Default__KeyPath="$DIYPLANNER_HTTPS_KEY"
export Logging__LogLevel__Default=Warning

cd "$repo"
dotnet tool restore
dotnet build backend/DiyPlanner.Api --configuration Release
dotnet ef database update --project backend/DiyPlanner.Api --configuration Release --no-build
dotnet backend/DiyPlanner.Api/bin/Release/net10.0/DiyPlanner.Api.dll >"$staging/api.log" 2>&1 &
api_pid=$!
cd "$frontend_dir"
node node_modules/vite/bin/vite.js >"$staging/vite.log" 2>&1 &
vite_pid=$!
for attempt in {1..40}; do
  if curl --cacert "$DIYPLANNER_HTTPS_CERT" -fsS https://localhost:5173/api/auth/csrf >/dev/null 2>&1; then
    npm run e2e -- "$@"
    exit
  fi
  if ! kill -0 "$api_pid" "$vite_pid" 2>/dev/null; then break; fi
  sleep 1
done
cat "$staging/api.log" "$staging/vite.log" >&2
exit 1
