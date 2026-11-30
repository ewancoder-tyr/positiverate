"""Zips a folder, with the folder itself as the top-level entry."""
import pathlib
import sys
import zipfile

source, target = pathlib.Path(sys.argv[1]), sys.argv[2]
with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for path in sorted(source.rglob("*")):
        # A folder with nothing in it is kept too: the school alone comes with an empty courses folder.
        if path.is_file() or (path.is_dir() and not any(path.iterdir())):
            z.write(path, pathlib.Path(source.name) / path.relative_to(source))
