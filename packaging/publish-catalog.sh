#!/usr/bin/env bash
# Publishes every finished course of courses/ into the local catalog (release/catalog): the school-only download gets its courses
# there, and the download with courses (packaging/SHIPPED-COURSES) gets its updates there.
# Usage: packaging/publish-catalog.sh [--pending] [catalog folder]
#
# --pending publishes nothing and prints one line per course version that would be published.
#
# A course whose version the catalog already holds is skipped: to publish a change, raise "version" in its
# manifest.json first. A course whose manifest says "unfinished" is never published. Each is published as official
# (--official) and voiced with the checkout's Piper (tools/piper). Nothing is uploaded: afterwards run
# `node site/catalog-up.mjs release/catalog`, then check that the live index
# (https://positiverate.typingrealm.org/catalog/index.json) lists what was published. ./upload-catalog.sh does all three.
set -euo pipefail

pending=
if [[ "${1:-}" == --pending ]]; then
  pending=1
  shift
fi

root="$(cd "$(dirname "$0")/.." && pwd -P)"
catalog="${1:-$root/release/catalog}"
publish() { (cd "$root" && dotnet run --project src/PositiveRate.Publish -c Release -v quiet -- "$@"); }

# The bit rate of the spoken lines in a course's archive, in kbit/s of Opus: the same as a download's (build-release.sh).
opus_kbps=16

mkdir -p "$catalog"
listed="$(publish list --catalog "$catalog")"
for folder in "$root"/courses/*/; do
  id="$(basename "$folder")"
  version="$(python3 -I -c 'import json, sys; print(json.load(open(sys.argv[1]))["version"])' "$folder/manifest.json")"
  if python3 -I -c 'import json, sys; sys.exit(0 if json.load(open(sys.argv[1])).get("unfinished") else 1)' "$folder/manifest.json"; then
    [[ -n "$pending" ]] || echo "$id is unfinished: not published."
    continue
  fi
  if grep -q "^$id version $version " <<< "$listed"; then
    [[ -n "$pending" ]] || echo "$id version $version is in the catalog already."
    continue
  fi
  if [[ -n "$pending" ]]; then
    echo "$id version $version"
    continue
  fi
  publish publish "$folder" --catalog "$catalog" --official --opus "$opus_kbps"
done
[[ -n "$pending" ]] || publish list --catalog "$catalog"
