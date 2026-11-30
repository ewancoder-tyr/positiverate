#!/usr/bin/env bash
# Restart Positive Rate: builds everything, stops the school that is already
# running (if any), and starts it again. With nothing running it just starts.
# The old school keeps running until the builds have succeeded.
#
#   ./restart.sh            build the web app and the server, then restart
#   ./restart.sh --no-web   skip the web build (use the existing web/dist)
set -euo pipefail

cd "$(dirname "$(readlink -f "$0")")"
exec ./start.sh --restart "$@"
