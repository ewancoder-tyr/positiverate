#!/usr/bin/env bash
# Start the whole Positive Rate app (the program is named positiverate): builds the web app, then runs the
# server + connector host at http://localhost:4300 (see src/PositiveRate.Host/appsettings.json).
#
#   ./start.sh            build the web app and start
#   ./start.sh --no-web   skip the web build (use the existing web/dist)
#   ./start.sh --restart  stop a school that is already running, then start
#                         (what ./restart.sh does)
set -euo pipefail

cd "$(dirname "$(readlink -f "$0")")"

# The .NET 11 SDK (global.json) is installed per user in ~/.dotnet; the system
# dotnet in /usr/bin has older SDKs only.
if [[ -x "$HOME/.dotnet/dotnet" ]]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$HOME/.dotnet:$PATH"
fi

build_web=1
restart=0
for arg in "$@"; do
  case "$arg" in
    --no-web) build_web=0 ;;
    --restart) restart=1 ;;
    *) echo "Unknown option: $arg" >&2; exit 1 ;;
  esac
done

if (( build_web )); then
  echo "==> Building web app"
  pushd web >/dev/null
  if [[ ! -d node_modules ]]; then
    npm ci
  fi
  npx ng build
  popd >/dev/null
fi

# The running schools of this checkout, leaving out the temporary ones that
# the dev tools start on another address (--Urls=...).
running() {
  local pid
  for pid in $(pgrep -x positiverate || true); do
    [[ "$(readlink -f "/proc/$pid/exe" 2>/dev/null)" == "$PWD"/* ]] || continue
    tr '\0' '\n' <"/proc/$pid/cmdline" 2>/dev/null | grep -q '^--Urls=' && continue
    echo "$pid"
  done
}

stop_running() {
  local pids
  pids=$(running)
  [[ -n "$pids" ]] || return 0
  echo "==> Stopping the running school (pid" $pids")"
  kill $pids 2>/dev/null || true
  for _ in $(seq 50); do
    [[ -z "$(running)" ]] && return 0
    sleep 0.2
  done
  echo "==> It did not stop in 10 s, killing it"
  kill -9 $(running) 2>/dev/null || true
  sleep 0.5
}

if (( restart )); then
  # Build first, so a compile error leaves the old school running.
  echo "==> Building server"
  dotnet build src/PositiveRate.Host
  stop_running
  echo "==> Starting server and connector on http://localhost:4300 (Ctrl+C to stop)"
  exec dotnet run --no-build --project src/PositiveRate.Host
fi

echo "==> Starting server and connector on http://localhost:4300 (Ctrl+C to stop)"
exec dotnet run --project src/PositiveRate.Host
