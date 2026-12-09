#!/usr/bin/env bash
# Authenticated OWASP ZAP API scan (active) against a backend started from this checkout.
#
# Needs an EMPTY Postgres database (the scan writes junk data into it), reachable through the
# standard PGHOST / PGPORT / PGUSER / PGPASSWORD / PGDATABASE variables, plus docker, dotnet,
# dotnet-ef, openssl, psql, curl and python3. Never point it at a shared or production database.
#
# Usage: bash .github/scripts/zap-api-scan.sh [report-dir]     (default: zap-reports)
# Exit code: 0 clean, 1 ZAP FAIL, 2 ZAP WARN (e.g. a 500 response), 3 ZAP error, 4 setup error.
set -euo pipefail

REPO_ROOT=$(cd "$(dirname "$0")/../.." && pwd)
OUT_DIR=$(mkdir -p "${1:-zap-reports}" && cd "${1:-zap-reports}" && pwd)
API=http://localhost:5136
ZAP_IMAGE=ghcr.io/zaproxy/zaproxy@sha256:d0fa70b1d435b883ed66ab97f8b50a5406dc75e9fbaeef80a8884293c8f9437c # 2.17.1
SCAN_EMAIL=zap-user@example.test
SCAN_PASSWORD='ZapTest!2026pass'
# BCrypt hash of SCAN_PASSWORD. Only ever inserted into the throwaway scan database.
SCAN_PASSWORD_HASH='$2a$11$pPPXQjXTkEbJJ0wM4aml9OMkmTJEBoKt4q8mAR2xf3LChTmQ0vhNG'

: "${PGHOST:?}" "${PGPORT:?}" "${PGUSER:?}" "${PGPASSWORD:?}" "${PGDATABASE:?}"

WORK=$(mktemp -d)
API_PID=""
cleanup() {
  [[ -n "$API_PID" ]] && kill "$API_PID" 2>/dev/null || true
  rm -rf "$WORK"
}
trap cleanup EXIT
fail() { echo "::error::$*" >&2; [[ -f "$WORK/api.log" ]] && tail -40 "$WORK/api.log" >&2; exit 4; }
step() { echo; echo "=== $* ==="; }

export ASPNETCORE_ENVIRONMENT=Development   # Swagger on, emails only logged (no Azure connection string)
export ConnectionStrings__Default="Host=$PGHOST;Port=$PGPORT;Database=$PGDATABASE;Username=$PGUSER;Password=$PGPASSWORD"
export Jwt__ExpiryMinutes=240              # the access token must outlive the active scan

step "Throwaway JWT signing certificate"
CERT_PASSWORD=$(openssl rand -hex 24)
openssl req -x509 -newkey rsa:2048 -keyout "$WORK/key.pem" -out "$WORK/cert.pem" -days 1 -nodes \
  -subj "/CN=ZAP scan only" 2>/dev/null
openssl pkcs12 -export -out "$WORK/jwt.pfx" -inkey "$WORK/key.pem" -in "$WORK/cert.pem" -passout "pass:$CERT_PASSWORD"
export Jwt__CertificatePassword="$CERT_PASSWORD"
Jwt__CertificateBase64=$(base64 -w0 "$WORK/jwt.pfx")
export Jwt__CertificateBase64

step "Build API"
# Restores NuGet packages too: dotnet ef reads project metadata before building and needs
# obj/project.assets.json to exist, which a fresh CI checkout does not have.
dotnet build "$REPO_ROOT/backend/App.WebApi/App.WebApi.csproj" -nologo -v quiet || fail "build failed"

step "Apply migrations"
(cd "$REPO_ROOT/backend" && dotnet ef database update --no-build --project App.Persistence --startup-project App.WebApi) \
  | tail -2 || fail "migrations failed"

step "Seed scan users (normal user + admin, email verified)"
psql -v ON_ERROR_STOP=1 -q <<SQL || fail "seeding users failed"
INSERT INTO "Users" ("CreatedDate","Email","EmailVerification","FailedLoginAttempts","Guid","IsActive","PasswordHash","Role")
VALUES (now(),'$SCAN_EMAIL',true,0,gen_random_uuid(),true,'$SCAN_PASSWORD_HASH',0),
       (now(),'zap-admin@example.test',true,0,gen_random_uuid(),true,'$SCAN_PASSWORD_HASH',1);
INSERT INTO "UserDetails" ("CreatedDate","FirstName","Guid","IsActive","LastName","UserId")
SELECT now(),'Zap',gen_random_uuid(),true,'Scan',"Id" FROM "Users" WHERE "Email" LIKE 'zap-%@example.test';
SQL

step "Start API"
(cd "$REPO_ROOT/backend/App.WebApi" && exec dotnet run --no-build --launch-profile http > "$WORK/api.log" 2>&1) &
API_PID=$!
for _ in $(seq 1 180); do curl -sf "$API/health" > /dev/null && break; sleep 1; done
curl -sf "$API/health" > /dev/null || fail "API did not start"

step "Log in and create scan data"
TOKEN=$(curl -sf -X POST "$API/api/auth/login" -H 'Content-Type: application/json' \
  -d "{\"email\":\"$SCAN_EMAIL\",\"password\":\"$SCAN_PASSWORD\"}" \
  | python3 -c 'import sys,json; print(json.load(sys.stdin)["accessToken"])') || fail "login failed"

ADVERT_ID=$(curl -sf -X POST "$API/api/adverts" -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' -d '{
  "title":"ZAP seed apartment","description":"<p>Seed advert for scanning</p>","price":50000,"surfaceArea":60,
  "rooms":2,"floor":3,"type":"Sale","buildingType":"Apartment","levels":9,
  "address":{"country":"Moldova","city":"Chisinau","region":"Centru","streetAddress":"Stefan cel Mare","streetNumber":"1"}}' \
  | python3 -c 'import sys,json; print(json.load(sys.stdin)["id"])') || fail "creating seed advert failed"

python3 - "$WORK/photo.png" <<'PY'
import struct, sys, zlib
def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)
png = (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 1, 1, 8, 2, 0, 0, 0))
       + chunk(b'IDAT', zlib.compress(b'\x00\xff\x00\x00')) + chunk(b'IEND', b''))
open(sys.argv[1], 'wb').write(png)
PY
PHOTO_ID=$(curl -sf -X POST "$API/api/adverts/$ADVERT_ID/photos" -H "Authorization: Bearer $TOKEN" \
  -F "file=@$WORK/photo.png" | python3 -c 'import sys,json; print(json.load(sys.stdin)["uuid"])') \
  || fail "uploading seed photo failed"
echo "advert $ADVERT_ID, photo $PHOTO_ID"

step "Prepare OpenAPI definition"
# ZAP fills path parameters with their name ("uuid"), which the :guid route constraint turns into
# a 404, so the endpoints would never really be attacked. Give every path parameter a real id.
curl -sf "$API/swagger/v1/swagger.json" -o "$WORK/swagger.json" || fail "could not download swagger.json"
chmod 777 "$OUT_DIR"
python3 - "$WORK/swagger.json" "$OUT_DIR/openapi-with-ids.json" "$ADVERT_ID" "$PHOTO_ID" "$API" <<'PY'
import json, sys
source, target, advert_id, photo_id, api = sys.argv[1:]
spec = json.load(open(source))
for operations in spec['paths'].values():
    for operation in operations.values():
        for parameter in operation.get('parameters', []):
            if parameter.get('in') == 'path':
                value = photo_id if parameter['name'].lower().startswith('photo') else advert_id
                parameter['example'] = value
                parameter.setdefault('schema', {})['example'] = value
# Deleting the seed advert early would turn the rest of the scan into 404s.
spec['paths'].get('/api/adverts/{uuid}', {}).pop('delete', None)
spec['servers'] = [{'url': api}]
json.dump(spec, open(target, 'w'))
PY

step "ZAP API scan (active)"
cp "$REPO_ROOT/.zap/api-scan-rules.tsv" "$OUT_DIR/api-scan-rules.tsv"
set +e
docker run --rm --network host -v "$OUT_DIR:/zap/wrk:rw" \
  -e ZAP_AUTH_HEADER=Authorization -e ZAP_AUTH_HEADER_VALUE="Bearer $TOKEN" \
  "$ZAP_IMAGE" zap-api-scan.py \
  -t /zap/wrk/openapi-with-ids.json -f openapi -O "$API" \
  -c api-scan-rules.tsv \
  -r zap-api-report.html -J zap-api-report.json -w zap-api-report.md
ZAP_EXIT=$?
set -e

if grep -q "Unhandled exception" "$WORK/api.log"; then
  echo "::warning::The API logged unhandled exceptions during the scan:"
  grep -A3 "Unhandled exception" "$WORK/api.log" | head -40
fi

rm -f "$OUT_DIR/api-scan-rules.tsv"
echo "ZAP exit code: $ZAP_EXIT (reports in $OUT_DIR)"
exit "$ZAP_EXIT"
