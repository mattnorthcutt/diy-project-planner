#!/usr/bin/env bash
set -euo pipefail

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
staging=$(mktemp -d)
name="diy-prod-${staging##*.}"
network="$name"
db="$name-db"
api="$name-api"
edge="$name-edge"
image="diyplanner-production:$name"
cleanup() {
  if [[ $1 != 0 ]]; then
    docker logs --tail 50 "$api" >&2 || true
  fi
  docker rm -f "$edge" "$api" "$db" >/dev/null 2>&1 || true
  docker network rm "$network" >/dev/null 2>&1 || true
  docker image rm "$image" >/dev/null 2>&1 || true
  rm -rf -- "$staging"
}
trap 'cleanup "$?"' EXIT
trap 'echo "Production verification failed at line $LINENO." >&2' ERR
wait_for() {
  for attempt in {1..45}; do
    if "$@" >/dev/null 2>&1; then return 0; fi
    sleep 1
  done
  "$@"
}

docker build -t "$image" .
docker network create "$network" >/dev/null
mkdir "$staging/db" "$staging/edge"
for domain in db localhost; do
  folder="$staging/db"
  if [[ "$domain" == localhost ]]; then folder="$staging/edge"; fi
  openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj "/CN=$domain" \
    -addext "subjectAltName=DNS:$domain" -keyout "$folder/key.pem" -out "$folder/cert.pem" 2>/dev/null
done
export ProductionDeployment__KeyCertificatePassword
ProductionDeployment__KeyCertificatePassword=$(openssl rand -hex 24)
export ProductionDeployment__KeyCertificateBase64
ProductionDeployment__KeyCertificateBase64=$(openssl pkcs12 -export \
  -inkey "$staging/edge/key.pem" -in "$staging/edge/cert.pem" \
  -passout env:ProductionDeployment__KeyCertificatePassword | base64 -w0)
db_password=$(openssl rand -hex 24)
app_password=$(openssl rand -hex 24)
docker run -d --name "$db" --network "$network" --network-alias db \
  -e POSTGRES_PASSWORD="$db_password" -e POSTGRES_DB=planner \
  -v "$staging/db:/certs:ro" postgres:16 bash -ec '
    install -o postgres -m 0600 /certs/key.pem /tmp/tls.key
    install -o postgres -m 0644 /certs/cert.pem /tmp/tls.crt
    exec docker-entrypoint.sh postgres -c ssl=on -c ssl_cert_file=/tmp/tls.crt -c ssl_key_file=/tmp/tls.key
  ' >/dev/null
wait_for docker exec "$db" pg_isready -h localhost -U postgres
docker create --name "$api" "$image" >/dev/null
docker cp "$api:/release/migrations.sql" "$staging/migrations.sql"
docker rm "$api" >/dev/null
for pass in apply reapply; do
  docker exec -e PGPASSWORD="$db_password" -e PGSSLMODE=verify-full \
    -e PGSSLROOTCERT=/certs/cert.pem -i "$db" psql -h db -U postgres -d planner -v ON_ERROR_STOP=1 \
    <"$staging/migrations.sql" >"$staging/$pass.log" || { cat "$staging/$pass.log"; exit 1; }
done
docker exec -i "$db" psql -U postgres -d planner -v ON_ERROR_STOP=1 >/dev/null <<SQL
CREATE ROLE planner_app LOGIN PASSWORD '$app_password';
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO planner_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO planner_app;
REVOKE ALL ON "__EFMigrationsHistory", "DataProtectionKeys" FROM planner_app;
GRANT SELECT, INSERT ON "DataProtectionKeys" TO planner_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO planner_app;
SQL
export ConnectionStrings__DefaultConnection="Host=db;Database=planner;Username=planner_app;Password=$app_password;SSL Mode=VerifyFull;GSS Encryption Mode=Disable;Root Certificate=/tmp/postgres-ca.pem;Maximum Pool Size=10"
start_api() {
  docker create --name "$api" --network "$network" --network-alias api \
    --cpus 0.1 --memory 512m --memory-swap 512m \
    -e 'AllowedHosts=localhost;planner.test' -e ProductionDeployment__HttpsAtIngress=true \
    -e ProductionDeployment__KeyCertificateBase64 -e ProductionDeployment__KeyCertificatePassword \
    -e ProductionDeployment__PreviousKeyCertificateBase64 -e ProductionDeployment__PreviousKeyCertificatePassword \
    -e ConnectionStrings__DefaultConnection "$image" >/dev/null
  # Copy only the disposable public CA into this container's own writable layer.
  docker cp "$staging/db/cert.pem" "$api:/tmp/postgres-ca.pem"
  docker start "$api" >/dev/null
  [[ $(docker inspect -f '{{len .Mounts}}' "$api") == 0 ]]
}
start_api
cat >"$staging/edge.conf" <<'NGINX'
server {
    listen 80;
    return 308 https://$http_host$request_uri;
}
server {
    listen 443 ssl;
    ssl_certificate /certs/cert.pem;
    ssl_certificate_key /certs/key.pem;
    location / {
        resolver 127.0.0.11 valid=1s ipv6=off;
        set $backend http://api:8080;
        proxy_pass $backend;
        proxy_set_header Host $http_host;
        proxy_set_header X-Forwarded-Proto https;
    }
}
NGINX
docker run -d --name "$edge" --network "$network" -p 127.0.0.1::443 -p 127.0.0.1::80 \
  -v "$staging/edge:/certs:ro" -v "$staging/edge.conf:/etc/nginx/conf.d/default.conf:ro" nginx:alpine >/dev/null
port=$(docker port "$edge" 443/tcp | cut -d: -f2)
http_port=$(docker port "$edge" 80/tcp | cut -d: -f2)
export DIYPLANNER_E2E_URL="https://localhost:$port"
request() { curl --cacert "$staging/edge/cert.pem" -sS "$@"; }
wait_for request -f "$DIYPLANNER_E2E_URL/health"
[[ $(curl -sS -o /dev/null -w '%{http_code}' "http://localhost:$http_port/health") == 308 ]]
[[ $(docker exec "$api" id -u) != 0 ]]
for path in /api /API/missing /api/missing.json /swagger /assets/missing.js; do
  [[ $(request -o "$staging/missing" -w '%{http_code}' "$DIYPLANNER_E2E_URL$path") == 404 ]]
  [[ ! -s "$staging/missing" ]]
done
[[ $(request -H 'Host: untrusted.invalid' -o /dev/null -w '%{http_code}' "$DIYPLANNER_E2E_URL/") == 400 ]]
request -f -H 'Host: planner.test' -D "$staging/headers" "$DIYPLANNER_E2E_URL/projects/deep-link" >"$staging/index.html"
asset=$(sed -n 's|.*src="\(/assets/[^"]*\)".*|\1|p' "$staging/index.html")
request -f -D "$staging/asset-headers" "$DIYPLANNER_E2E_URL$asset" >/dev/null
grep -qi '^content-type: .*javascript' "$staging/asset-headers"
grep -qi '^strict-transport-security:' "$staging/headers"
grep -qi '^content-security-policy:' "$staging/headers"
(
  cd frontend
  npm run e2e
)
cookie="$staging/cookies"
csrf() {
  request -f -b "$cookie" -c "$cookie" "$DIYPLANNER_E2E_URL/api/auth/csrf" | python3 -c 'import json, sys; print(json.load(sys.stdin)["requestToken"])'
}
credentials='{"userName":"restart-check","password":"synthetic restart test passphrase"}'
touch "$cookie"
for action in register login; do
  token=$(csrf)
  request -f -b "$cookie" -c "$cookie" -H "X-CSRF-TOKEN: $token" -H 'Content-Type: application/json' \
    -d "$credentials" "$DIYPLANNER_E2E_URL/api/auth/$action"
done
token=$(csrf)
# Check that persisted key XML is encrypted without emitting the key records.
[[ $(docker exec -e PGPASSWORD="$app_password" -e PGSSLMODE=verify-full \
  -e PGSSLROOTCERT=/certs/cert.pem "$db" psql -h db -U planner_app -d planner -At -v ON_ERROR_STOP=1 \
  -c 'SELECT count(*) > 0 AND bool_and("Xml" LIKE $$%encryptedSecret%$$) FROM "DataProtectionKeys"') == t ]]
[[ $(docker exec "$db" psql -U postgres -d planner -At -v ON_ERROR_STOP=1 \
  -c "SELECT NOT has_table_privilege('planner_app', '\"DataProtectionKeys\"', 'UPDATE,DELETE') AND NOT has_schema_privilege('planner_app', 'public', 'CREATE')") == t ]]
original=$(docker inspect -f '{{.Id}}' "$api")
peak=$(docker exec "$api" cat /sys/fs/cgroup/memory.peak)
[[ "$peak" -gt 0 && "$peak" -lt 536870912 ]]
printf 'Application peak cgroup memory before replacement: %s bytes under 512 MiB and 0.1 CPU caps.\n' "$peak"
docker stop "$api" >/dev/null
docker rm "$api" >/dev/null
export ProductionDeployment__PreviousKeyCertificateBase64="$ProductionDeployment__KeyCertificateBase64"
export ProductionDeployment__PreviousKeyCertificatePassword="$ProductionDeployment__KeyCertificatePassword"
ProductionDeployment__KeyCertificatePassword=$(openssl rand -hex 24)
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=replacement wrapping certificate' \
  -keyout "$staging/replacement.key" -out "$staging/replacement.crt" 2>/dev/null
ProductionDeployment__KeyCertificateBase64=$(openssl pkcs12 -export \
  -inkey "$staging/replacement.key" -in "$staging/replacement.crt" \
  -passout env:ProductionDeployment__KeyCertificatePassword | base64 -w0)
start_api
[[ $(docker inspect -f '{{.Id}}' "$api") != "$original" ]]
wait_for request -f "$DIYPLANNER_E2E_URL/health"
request -f -b "$cookie" "$DIYPLANNER_E2E_URL/api/auth/me" | python3 -c 'import json, sys; sys.exit(json.load(sys.stdin)["userName"] != "restart-check")'
request -f -b "$cookie" -c "$cookie" -H "X-CSRF-TOKEN: $token" -X POST "$DIYPLANNER_E2E_URL/api/auth/logout"
[[ $(request -b "$cookie" -o /dev/null -w '%{http_code}' "$DIYPLANNER_E2E_URL/api/auth/me") == 401 ]]
echo "Verified the production image, PostgreSQL migrations over TLS, browser workflows, and encrypted sessions and CSRF across complete container replacement without mounts."
