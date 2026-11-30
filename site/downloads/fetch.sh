#!/bin/sh
# Mirrors one published release into /downloads, the folder the site serves: every file /SHA256SUMS names is
# fetched from RELEASE_ADDRESS unless it is there already, and kept only when its checksum is the listed one.
# A file arrives under another name first, so the site never serves half of one. Older releases stay, unlisted.
set -eu

cd /downloads
while read -r sum file; do
  if [ -f "$file" ] && echo "$sum  $file" | sha256sum -c -s; then
    continue
  fi
  echo "Fetching $file"
  wget -q -T 60 -O "$file.part" "$RELEASE_ADDRESS/$file"
  if ! echo "$sum  $file.part" | sha256sum -c -s; then
    rm -f "$file.part"
    echo "$file is not the file the release lists: its checksum differs." >&2
    exit 1
  fi
  mv "$file.part" "$file"
done < /SHA256SUMS

# Last, so the checksums never name a file that has not arrived.
cp /SHA256SUMS SHA256SUMS.part
mv SHA256SUMS.part SHA256SUMS
echo "The downloads are those of $RELEASE_ADDRESS"
