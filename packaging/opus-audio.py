#!/usr/bin/env python3
"""Turns the spoken lines of a release folder into Opus: far smaller than mp3 for speech, and decoded by the school's own pages.

Usage: opus-audio.py <release folder> <cache folder> [kbit/s]

Every mp3 named as a line's audio (32 hexadecimal digits) in the school's voice packs (voice/<pack>/) and in each course's voices and
fallback audio (courses/<course>/voice/<voice>/, courses/<course>/voice-fallback/) is replaced by an Opus file of the same name ending
in .opus. Nothing else is touched: a pack.json stays as it is, and the checkout keeps its mp3s, which are the recordings themselves.
The cache holds each line once, named by the mp3's own checksum and the bit rate, so every system's download gets the same files and a
build only encodes what is new. Needs ffmpeg with libopus.
"""
import concurrent.futures
import hashlib
import os
import pathlib
import re
import shutil
import subprocess
import sys

LINE = re.compile(r"^[0-9A-F]{32}\.mp3$")


def fail(message):
    sys.exit(f"opus-audio: {message}")


def folders(release):
    """The folders that hold lines' audio, as the school looks for it."""
    for pack in sorted((release / "voice").glob("*/")):
        yield pack
    for course in sorted((release / "courses").glob("*/")):
        yield from sorted((course / "voice").glob("*/"))
        if (course / "voice-fallback").is_dir():
            yield course / "voice-fallback"


def encode(mp3, cached, rate):
    """One line into the cache: mono, tuned for speech. Written under another name first, so a build that is stopped leaves no half file."""
    partial = cached.with_suffix(f".{os.getpid()}.part")
    done = subprocess.run(
        ["ffmpeg", "-loglevel", "error", "-y", "-i", str(mp3), "-ac", "1", "-c:a", "libopus", "-b:a", f"{rate}k", "-application", "voip", "-f", "opus", str(partial)],
        capture_output=True, text=True)
    if done.returncode != 0 or not partial.is_file() or partial.stat().st_size == 0:
        partial.unlink(missing_ok=True)
        fail(f"ffmpeg could not encode {mp3}: {done.stderr.strip()[-500:]}")
    with partial.open("rb") as made:
        head = made.read(36)
    if head[:4] != b"OggS" or head[28:36] != b"OpusHead":
        partial.unlink(missing_ok=True)
        fail(f"what ffmpeg made of {mp3} is not Opus in an Ogg file.")
    partial.replace(cached)


def main():
    if len(sys.argv) not in (3, 4):
        fail("usage: opus-audio.py <release folder> <cache folder> [kbit/s]")
    release, cache = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    rate = int(sys.argv[3]) if len(sys.argv) == 4 else 16
    if shutil.which("ffmpeg") is None:
        fail("ffmpeg is not installed. It is needed, with libopus, to make the Opus files.")
    cache.mkdir(parents=True, exist_ok=True)

    lines = [mp3 for folder in folders(release) for mp3 in sorted(folder.iterdir()) if mp3.is_file() and not mp3.is_symlink() and LINE.match(mp3.name)]
    if not lines:
        fail(f"{release} holds no line's audio.")
    wanted = {mp3: cache / f"{hashlib.sha256(mp3.read_bytes()).hexdigest()}-{rate}k.opus" for mp3 in lines}
    missing = {cached: mp3 for mp3, cached in wanted.items() if not cached.is_file()}
    with concurrent.futures.ThreadPoolExecutor(max_workers=os.cpu_count() or 4) as pool:
        for result in [pool.submit(encode, mp3, cached, rate) for cached, mp3 in missing.items()]:
            result.result()

    before = after = 0
    for mp3, cached in wanted.items():
        before += mp3.stat().st_size
        after += cached.stat().st_size
        shutil.copyfile(cached, mp3.with_suffix(".opus"))
        mp3.unlink()
    print(f"{len(lines)} lines as Opus at {rate} kbit/s ({len(missing)} encoded now): {before / 1e6:.1f} MB of mp3 became {after / 1e6:.1f} MB.")


main()
