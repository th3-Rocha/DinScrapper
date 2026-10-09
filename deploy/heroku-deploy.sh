#!/usr/bin/env bash
# Deploys the v2 server to Heroku from this machine, using deploy/.env.production.
# Safe to re-run: it only creates the app if missing and never deletes anything.
set -euo pipefail

cd "$(dirname "$0")"
ENV_FILE=".env.production"
[[ -f "$ENV_FILE" ]] || { echo "Missing deploy/$ENV_FILE — copy .env.production.example and fill it in."; exit 1; }

ENV_HEROKU_API_KEY="${HEROKU_API_KEY:-}"   # an already-exported key wins over an empty one in the file
set -a; source "$ENV_FILE"; set +a
HEROKU_API_KEY="${HEROKU_API_KEY:-$ENV_HEROKU_API_KEY}"
: "${HEROKU_APP_NAME:?Set HEROKU_APP_NAME in $ENV_FILE}"
: "${DATABASE_URL:?Set DATABASE_URL in $ENV_FILE}"

# Auth: HEROKU_API_KEY from the file if set, otherwise the existing `heroku login` session.
if [[ -n "${HEROKU_API_KEY:-}" ]]; then
  export HEROKU_API_KEY
else
  unset HEROKU_API_KEY
fi
heroku auth:whoami >/dev/null 2>&1 || {
  echo "Not logged in to Heroku. Run 'heroku login' (or set HEROKU_API_KEY in $ENV_FILE)."
  exit 1
}

APP="$HEROKU_APP_NAME"
step() { printf '\n\033[1;34m▶ %s\033[0m\n' "$*"; }

step "Checking app '$APP'"
if ! heroku apps:info -a "$APP" >/dev/null 2>&1; then
  echo "App not found — creating it (region ${HEROKU_REGION:-us}, container stack)"
  heroku apps:create "$APP" --stack container --region "${HEROKU_REGION:-us}"
else
  heroku stack:set container -a "$APP" >/dev/null
fi

if [[ -z "${JOBNATOR_API_TOKEN:-}" ]]; then
  JOBNATOR_API_TOKEN="$(heroku config:get JOBNATOR_API_TOKEN -a "$APP" || true)"
  if [[ -z "$JOBNATOR_API_TOKEN" ]]; then
    JOBNATOR_API_TOKEN="$(openssl rand -hex 32)"
    echo "Generated a new JOBNATOR_API_TOKEN"
  fi
  # Remember it locally so the next run (and you) can use it.
  sed -i "s|^JOBNATOR_API_TOKEN=.*|JOBNATOR_API_TOKEN=$JOBNATOR_API_TOKEN|" "$ENV_FILE"
fi

if [[ -z "${PUBLIC_URL:-}" ]]; then
  PUBLIC_URL="$(heroku apps:info -a "$APP" --json | sed -n 's/.*"web_url": *"\([^"]*\)".*/\1/p' | head -1)"
  PUBLIC_URL="${PUBLIC_URL%/}"
fi

step "Setting config vars"
vars=(DATABASE_URL="$DATABASE_URL" JOBNATOR_API_TOKEN="$JOBNATOR_API_TOKEN" PUBLIC_URL="$PUBLIC_URL")
[[ -n "${EXPO_ACCESS_TOKEN:-}" ]] && vars+=(EXPO_ACCESS_TOKEN="$EXPO_ACCESS_TOKEN")
heroku config:set -a "$APP" "${vars[@]}" >/dev/null
echo "DATABASE_URL, JOBNATOR_API_TOKEN, PUBLIC_URL set"

step "Building image"
IMAGE="registry.heroku.com/$APP/web"
docker build --platform linux/amd64 -t "$IMAGE" ../server

step "Pushing image"
heroku container:login
docker push "$IMAGE"

step "Releasing"
heroku container:release web -a "$APP"

step "Waiting for the app to start"
for _ in $(seq 1 30); do
  if curl -sf "$PUBLIC_URL/health/ready" >/dev/null; then
    echo "✅ $PUBLIC_URL is up and connected to the database"
    echo
    echo "Pair your phone: $PUBLIC_URL/pair?key=<JOBNATOR_API_TOKEN from deploy/$ENV_FILE>"
    exit 0
  fi
  sleep 5
done

echo "❌ App didn't become ready. Check: heroku logs --tail -a $APP"
exit 1
