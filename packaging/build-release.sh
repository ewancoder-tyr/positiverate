#!/usr/bin/env bash
# Builds self-contained releases into release/, each with the licenses of everything in it, and the archive of
# GPL source code that must be published beside them. Usage: packaging/build-release.sh [version]
# The version is packaging/VERSION's unless given (as 0.1.0-beta; the site says it as "Beta 0.1").
#
# For each system: Windows a zip, macOS a tar.gz per processor, Linux an AppImage and a tar.gz. The AppImage holds the
# same folder, read-only, and its launcher (packaging/appimage/AppRun) keeps the student's data in their own folders.
# Each comes twice: the school alone, which downloads its courses from the catalog, and the school with the courses of
# packaging/SHIPPED-COURSES in it (the file's name then ends in -with-course).
# Last, SHA256SUMS and release.json, the list the website's Download page is made from (packaging/release-list.mjs).
#
# With COURSES_FROM_CATALOG set to a catalog's address, the shipped courses are taken from that catalog, each in the
# version its manifest names, instead of from courses/. The pipeline builds so: recorded voices are not in git, and
# the catalog is where they are published.
#
# Runs on Linux and builds for every system. No download contains Piper: the build speaks every line the
# instructor can say with Piper here (dev/voice/piper-pack.mjs) and ships the audio as the fallback voice pack.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd -P)"
version="${1:-$(tr -d '[:space:]' < "$root/packaging/VERSION")}"
out="$root/release"
cache="$root/tools/release-cache"
piper_archive="https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_linux_x86_64.tar.gz"
piper_archive_sha256="a50cb45f355b7af1f6d758c1b360717877ba0a398cc8cbe6d2a7a3a26e225992"
# Named by the commit that holds the voice every release was spoken with: the voice at "main" has been trained again since.
voice="https://huggingface.co/rhasspy/piper-voices/resolve/cf910fb59f1d79ab3b625a63993a108751c6c25d/en/en_US/ryan/medium/en_US-ryan-medium.onnx"
voice_sha256="abf4c274862564ed647ba0d2c47f8ee7c9b717d27bdad9219100eb310db4047a"
voice_json_sha256="44034c056cb15681b2ad494307c7f3f2e4499d1253c700c711fa0a4607ffe78d"
# The address of a school started only to list the lines to speak.
lines_port=4391
# The bit rate of the spoken lines in a download, in kbit/s of Opus (16 is clear enough for speech).
opus_kbps=16
# The address of the trimmed program while it is proven on the fixture flights.
prove_port=4392
# The courses the larger download comes with (packaging/SHIPPED-COURSES, one id a line). Every course of courses/ is
# also in the catalog on the Courses page (packaging/publish-catalog.sh publishes them), each with its own audio, so a
# download's fallback pack speaks only the school's own lines and those of the courses in it.
shipped_courses="$(tr -s '[:space:]' ' ' < "$root/packaging/SHIPPED-COURSES")"

# Where the downloads and the GPL part's source archive are published. The notices name it.
site_url="${POSITIVERATE_SITE_URL:-https://positiverate.typingrealm.org}"
# What the aircraft model was built from. Change these together with the model.
c172p_commit="06c5f733d603e6d53c8d7f4c1300ffbbfd39f86a"
c172p_files="LICENSE README.md Models/c172-common.ac Models/fuselage.png Models/wing.png Models/tail.png
  Models/Liveries/N301DP/fuselage.png Models/Liveries/N301DP/wing.png Models/Liveries/N301DP/tail.png"
sources_name="positiverate-$version-gpl-sources"
# What packs the AppImage, and the runtime it starts with: the static one, which needs no libfuse2 on the student's system.
appimagetool_url="https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage"
appimagetool_sha256="ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0"
appimage_runtime_url="https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64"
appimage_runtime_sha256="2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d"
# The runtime's own source, and the source of libfuse (LGPL-2.1) that it links statically: offered in the source archive.
appimage_runtime_source="https://github.com/AppImage/type2-runtime/archive/refs/tags/20251108.tar.gz"
libfuse_source="https://github.com/libfuse/libfuse/releases/download/fuse-3.15.0/fuse-3.15.0.tar.xz"
libfuse_source_sha256="70589cfd5e1cff7ccd6ac91c86c01be340b227285c5e200baa284e401eea2ca0"

# fetch <address> <file> [sha256]: downloads the file unless the cache has it. With a checksum, the file is checked every
# time, a cached one too: what runs in this build or goes into a download must be the file that was looked at, whatever
# the address serves today. A cached file that fails the check is downloaded once more before the build gives up.
fetch() {
  if [ -n "${3:-}" ] && [ -f "$2" ] && ! echo "$3  $2" | sha256sum -c --status -; then rm -f "$2"; fi
  [ -f "$2" ] || { mkdir -p "$(dirname "$2")" && curl -fsSL --retry 4 --retry-delay 5 -o "$2.part" "$1" && mv "$2.part" "$2"; }
  [ -z "${3:-}" ] || echo "$3  $2" | sha256sum -c --status - || {
    echo "$2 is not the file this build expects: its checksum differs, so $1 has changed." >&2
    exit 1
  }
}

# The suffix of a download that includes the shipped courses.
with_course="-with-course"

# Prepares the shipped courses once for all systems, as a catalog archive holds them: the default voice, one sample line
# of every other voice, and the audio as Opus
# (the publishing tool's `ship`, or the catalog's own archive). The other voices are downloaded from the catalog, where
# publish-catalog.sh puts them.
ship_courses() {
  rm -rf "$cache/shipped"
  mkdir -p "$cache/shipped"
  for course in $shipped_courses; do
    if [ -n "${COURSES_FROM_CATALOG:-}" ]; then
      node "$root/packaging/course-from-catalog.mjs" "$COURSES_FROM_CATALOG" "$root/courses/$course" "$cache/shipped"
    else
      (cd "$root" && dotnet run --project src/PositiveRate.Publish -c Release -v quiet -- ship "courses/$course" --to "$cache/shipped" --opus "$opus_kbps" --cache "$cache/opus-lines")
    fi
  done
  rm -rf "$cache/shipped/.voice-cache"
}

# shipped <folder>: copies the shipped courses into it.
shipped() {
  mkdir -p "$1"
  for course in $shipped_courses; do cp -r "$cache/shipped/$course" "$1/$course"; done
}

mkdir -p "$cache"
# Only this build's own files: release/ also holds other things, such as a catalog published into release/catalog.
mkdir -p "$out"
rm -rf "$out"/positiverate-* "$out/SHA256SUMS" "$out/release.json"

# First, since it is the one step that depends on something done by hand: a course not yet published to the catalog
# stops the build here, before the minutes of building and speaking.
ship_courses

(cd "$root/web" && { [ -d node_modules ] || npm ci; } && npx ng build)
(cd "$root" && dotnet test PositiveRate.slnx --nologo -v quiet)

# The fallback voice pack: every line, spoken by Piper. Kept in the cache, so a build only speaks what is new.
# piper_pack <pack folder> [course ...]: the lines a school with those courses says, each as audio in the pack.
piper_pack() {
  local pack="$1"
  shift
  echo "Speaking the lines with Piper ($(basename "$pack"))"
  fetch "$piper_archive" "$cache/piper_linux_x86_64.tar.gz" "$piper_archive_sha256"
  fetch "$voice" "$cache/voice.onnx" "$voice_sha256"
  fetch "$voice.json" "$cache/voice.onnx.json" "$voice_json_sha256"
  [ -x "$cache/piper/piper" ] || tar -xzf "$cache/piper_linux_x86_64.tar.gz" -C "$cache"

  # The lines are asked of the school just built, started beside any school already running, with those courses alone.
  lines_data="$(mktemp -d)"
  mkdir -p "$lines_data/courses"
  for course in "$@"; do cp -r "$root/courses/$course" "$lines_data/courses/$course"; done
  (cd "$root/src/PositiveRate.Host" && exec dotnet "$(ls -t bin/Debug/*/positiverate.dll | head -1)" "--Urls=http://localhost:$lines_port" \
    "--Storage:DataDir=$lines_data" "--Courses:Dir=$lines_data/courses" --Courses:ExtraDir= --Connector:Enabled=false --Host:OpenBrowser=false >/dev/null 2>&1) &
  lines_school=$!
  trap 'kill "$lines_school" 2>/dev/null || true; rm -rf "$lines_data"' EXIT
  for _ in $(seq 100); do curl -fs -o /dev/null "http://localhost:$lines_port/api/speech/lines" && break; sleep 0.2; done
  BASE="http://localhost:$lines_port" PIPER="$cache/piper/piper" PIPER_VOICE="$cache/voice.onnx" \
    node "$root/dev/voice/piper-pack.mjs" "$pack"
  kill "$lines_school" 2>/dev/null || true
  rm -rf "$lines_data"
  trap - EXIT
}

build() {
  local rid="$1"
  local name="positiverate-$version-$rid"
  local dir="$out/$name"

  echo "Building $name"
  # Each runtime gets a clean build: leftovers from another runtime can produce an incomplete bundle.
  rm -rf "$root"/src/*/obj/Release "$root"/src/*/bin/Release
  dotnet publish "$root/src/PositiveRate.Host/PositiveRate.Host.csproj" -c Release -r "$rid" --self-contained -o "$dir" --nologo -v quiet \
    -p:Version="$version" \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:InvariantGlobalization=true \
    -p:PublishTrimmed=true \
    -p:EnableTrimAnalyzer=false \
    -p:DebugType=none

  # The trimmed program is not the one the tests ran (src/PositiveRate.Host/PositiveRate.Host.csproj says how it is trimmed).
  [ "$rid" = linux-x64 ] && prove "$dir"

  # A stale incremental build can silently leave dependencies out of the bundle.
  grep -aq "Microsoft.Data.Sqlite.dll" "$dir"/positiverate* || { echo "SQLite is missing from the $rid bundle." >&2; exit 1; }

  rm -f "$dir"/*.pdb "$dir"/web.config "$dir"/appsettings.Development.json "$dir"/*.staticwebassets.endpoints.json
  cp "$root/packaging/appsettings.json" "$dir/appsettings.json"
  cp "$root/packaging/README.txt" "$dir/README.txt"
  cp "$root/CHANGELOG.md" "$dir/CHANGELOG.md"
  cp -r "$root/web/dist/web/browser" "$dir/web"

  # Two downloads of each system: the school alone, whose courses are downloaded on its Courses page, and the school with
  # the courses of packaging/SHIPPED-COURSES in it. Both unpack into the same folder name.
  pack "$rid" "$dir" "$name" "$cache/voice-piper-school"
  shipped "$dir/courses"
  pack "$rid" "$dir" "$name$with_course" "$cache/voice-piper"
  rm -rf "$dir"
}

# pack <rid> <folder> <download's name> <fallback pack>: gives the folder its audio and its notices and packs it as a download.
pack() {
  local rid="$1" dir="$2" download="$3" fallback="$4"
  # A school with no course yet still needs the folder it will put them in.
  mkdir -p "$dir/courses"

  # The school's own audio is the fallback pack alone: a course carries its recorded voices itself (voice/ in the
  # checkout only says which voices are recorded, and keeps old recordings of lines reworded since).
  rm -rf "$dir/voice"
  mkdir -p "$dir/voice"
  cp -r "$fallback" "$dir/voice/piper"

  # The download carries every line as Opus, a third of the mp3s' size; the checkout keeps the mp3s (packaging/opus-audio.py).
  python3 -I "$root/packaging/opus-audio.py" "$dir" "$cache/opus" "$opus_kbps"

  python3 -I "$root/packaging/licenses.py" "$root" "$dir" "$rid" \
    "VERSION=$version" "SITE_URL=$site_url" "SOURCES_ARCHIVE=$sources_name.tar.gz" "C172P_COMMIT=$c172p_commit"

  case "$rid" in
    win-*) python3 -I "$root/packaging/zipdir.py" "$dir" "$out/$download.zip" ;;
    *) tar -czf "$out/$download.tar.gz" -C "$(dirname "$dir")" "$(basename "$dir")" ;;
  esac
  [ "$rid" = linux-x64 ] && appimage "$dir" "$download"
  return 0
}

# Proves the trimmed program, the one of this machine's system: started on an empty data folder with the checkout's courses, it is
# fed every fixture flight as a connector and a student would (dev/regression/feed.mjs). A refused course, a failed request, or an
# exception in its log stops the build. The other systems' programs are trimmed the same way and are not run here.
prove() {
  local dir="$1" data
  echo "Proving the trimmed program on the fixture flights"
  data="$(mktemp -d)"
  (cd "$dir" && exec ./positiverate "--Urls=http://localhost:$prove_port" "--Storage:DataDir=$data" "--Courses:Dir=$root/courses" \
    --Connector:Enabled=false --Host:OpenBrowser=false >"$data/school.log" 2>&1) &
  local school=$!
  trap 'kill "$school" 2>/dev/null || true' EXIT
  for _ in $(seq 100); do curl -fs -o /dev/null "http://localhost:$prove_port/api/live" && break; sleep 0.2; done
  curl -fs -o /dev/null "http://localhost:$prove_port/api/engine" || { echo "The trimmed program does not describe its engine." >&2; exit 1; }
  BASE="http://localhost:$prove_port" node "$root/dev/regression/feed.mjs" "$root" >/dev/null \
    || { echo "The trimmed program failed on a fixture flight. Its log: $data/school.log" >&2; exit 1; }
  kill "$school" 2>/dev/null || true
  trap - EXIT
  if grep -q "is refused\|Exception" "$data/school.log"; then
    echo "The trimmed program refused a course or threw. Its log: $data/school.log" >&2; exit 1
  fi
  rm -rf "$data"
}

# The Linux release as one AppImage: the release folder, read-only, under usr/lib/positiverate, started by packaging/appimage/AppRun.
appimage() {
  local dir="$1" name="$2"
  local appdir="$out/$name.AppDir"
  echo "Packing $name.AppImage"
  fetch "$appimagetool_url" "$cache/appimagetool-1.9.1-x86_64.AppImage" "$appimagetool_sha256"
  fetch "$appimage_runtime_url" "$cache/appimage-runtime-20251108-x86_64" "$appimage_runtime_sha256"
  chmod +x "$cache/appimagetool-1.9.1-x86_64.AppImage"

  rm -rf "$appdir"
  mkdir -p "$appdir/usr/lib"
  cp -a "$dir" "$appdir/usr/lib/positiverate"
  install -m 755 "$root/packaging/appimage/AppRun" "$appdir/AppRun"
  cp "$root/packaging/appimage/positiverate.desktop" "$root/packaging/appimage/positiverate.png" "$root/packaging/appimage/RUNTIME-NOTICES.txt" "$appdir/"
  cp -r "$root/packaging/appimage/licenses" "$appdir/runtime-licenses"
  ln -s positiverate.png "$appdir/.DirIcon"
  # Run unpacked, so the build needs no FUSE either.
  ARCH=x86_64 "$cache/appimagetool-1.9.1-x86_64.AppImage" --appimage-extract-and-run --no-appstream \
    --runtime-file "$cache/appimage-runtime-20251108-x86_64" "$appdir" "$out/$name.AppImage" >/dev/null
  chmod +x "$out/$name.AppImage"
  rm -rf "$appdir"
}

# The source code of the GPL part (the aircraft model), to publish in the same place as the downloads.
gpl_sources() {
  local dir="$out/$sources_name"
  echo "Building $sources_name"
  mkdir -p "$dir/c172p-model/converter"
  for file in $c172p_files; do
    fetch "https://raw.githubusercontent.com/c172p-team/c172p/$c172p_commit/$file" "$cache/c172p-$c172p_commit/$file"
  done
  cp -r "$cache/c172p-$c172p_commit" "$dir/c172p-model/upstream"
  cp "$root"/dev/model/*.mjs "$root/LICENSE" "$dir/c172p-model/converter/"
  # The AppImage's runtime: its source (MIT, with the libfuse patch it applies) and libfuse's (LGPL-2.1).
  mkdir -p "$dir/appimage-runtime"
  # No checksum: GitHub packs a tag's archive when it is asked for, and its bytes are not promised to stay the same.
  fetch "$appimage_runtime_source" "$cache/type2-runtime-20251108.tar.gz"
  fetch "$libfuse_source" "$cache/fuse-3.15.0.tar.xz" "$libfuse_source_sha256"
  cp "$cache/type2-runtime-20251108.tar.gz" "$cache/fuse-3.15.0.tar.xz" "$dir/appimage-runtime/"
  sed -e "s#@VERSION@#$version#" -e "s#@SITE_URL@#$site_url#" -e "s#@C172P_COMMIT@#$c172p_commit#" \
    "$root/packaging/legal/GPL-SOURCES-README.txt" > "$dir/README.txt"
  tar -czf "$out/$sources_name.tar.gz" -C "$out" "$sources_name"
  rm -rf "$dir"
}

piper_pack "$cache/voice-piper-school"
# shellcheck disable=SC2086
piper_pack "$cache/voice-piper" $shipped_courses
gpl_sources
build win-x64
build linux-x64
# macOS is built here too: .NET publishes and ad-hoc signs it from Linux.
build osx-arm64
build osx-x64

node "$root/packaging/release-list.mjs" "$version" "$out"
ls -lh "$out"
echo "Every course comes from the catalog too: ./upload-catalog.sh publishes them and copies the catalog up."
