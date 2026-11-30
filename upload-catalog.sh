#!/usr/bin/env bash
# Puts the course catalog on the public website: everything a deployment does not do by itself.
#
#   ./upload-catalog.sh        ask before publishing a course version the catalog does not hold yet
#   ./upload-catalog.sh --yes  publish them without asking
#
# Recorded voices are not in git, so the pipeline cannot pack a course: that happens here, from courses/ of this
# machine. Three steps: publish what is new into release/catalog (packaging/publish-catalog.sh), copy that folder
# to the server (site/catalog-up.mjs), and check that the site serves the same index.
#
# The server is the ssh alias `tyrmain`, so how to reach it is in the ssh configuration of whoever runs this.
# DEPLOY_HOST names another alias, CATALOG_DIR another folder there, CATALOG_ADDRESS another site to check.
#
# Run it once the site is deployed, and again before pushing a release whose courses changed: the release build
# takes the shipped courses from the live catalog.
set -euo pipefail

cd "$(dirname "$(readlink -f "$0")")"

# The .NET 11 SDK (global.json) is installed per user in ~/.dotnet; the system dotnet has older SDKs only.
if [[ -x "$HOME/.dotnet/dotnet" ]]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$HOME/.dotnet:$PATH"
fi

catalog=release/catalog
address="${CATALOG_ADDRESS:-https://positiverate.typingrealm.org/catalog/}"

# A published version is public at once and cannot be changed afterwards, only withdrawn: hence the question.
new="$(packaging/publish-catalog.sh --pending "$catalog")"
if [[ -n "$new" ]]; then
  echo "Not in the catalog yet:"
  sed 's/^/  /' <<< "$new"
  if [[ "${1:-}" != --yes ]]; then
    read -r -p "Publish them? [y/N] " answer
    [[ "$answer" == [yY]* ]] || new=
  fi
  if [[ -n "$new" ]]; then
    packaging/publish-catalog.sh "$catalog"
  else
    echo "Left unpublished: the catalog goes up as it is."
  fi
fi

node site/catalog-up.mjs "$catalog"

if curl --fail --silent --show-error --max-time 30 "${address%/}/index.json" | cmp --silent - "$catalog/index.json"; then
  echo "The site serves this catalog: ${address%/}/index.json"
else
  echo "The site does not serve this catalog's index at ${address%/}/index.json." >&2
  exit 1
fi
