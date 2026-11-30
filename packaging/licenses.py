"""Puts the license and notices of everything a release bundle contains into the bundle, and refuses a bundle with one missing.

Usage: licenses.py <repository root> <bundle folder> <runtime id> KEY=VALUE...
The KEY=VALUE pairs fill the @KEY@ marks in packaging/legal/THIRD-PARTY-NOTICES.txt.
"""
import json
import pathlib
import re
import shutil
import sys
import xml.etree.ElementTree as ET

root, bundle, rid = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), sys.argv[3]
marks = dict(pair.split("=", 1) for pair in sys.argv[4:])
legal = root / "packaging" / "legal"
out = bundle / "licenses"


def fail(message):
    sys.exit(f"Licenses of the {rid} bundle: {message}")


def copy(source, target):
    if not source.is_file() or source.stat().st_size == 0:
        fail(f"{source} is missing.")
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(source, target)


def own_license_and_notices():
    copy(root / "LICENSE", bundle / "LICENSE.txt")
    text = (legal / "THIRD-PARTY-NOTICES.txt").read_text(encoding="utf-8")
    for key, value in marks.items():
        text = text.replace(f"@{key}@", value)
    unfilled = re.findall(r"@[A-Z0-9_]+@", text)
    if unfilled:
        fail(f"THIRD-PARTY-NOTICES.txt has unfilled marks: {', '.join(sorted(set(unfilled)))}.")
    (bundle / "THIRD-PARTY-NOTICES.txt").write_text(text, encoding="utf-8")
    shutil.copytree(legal / "licenses", out, dirs_exist_ok=True)


def assets():
    path = root / "src" / "PositiveRate.Host" / "obj" / "project.assets.json"
    if not path.is_file():
        fail(f"{path} is missing: publish the program first.")
    return json.loads(path.read_text(encoding="utf-8"))


def dotnet_runtime(project):
    """The runtime's own license and notices, from the runtime packs this publish used."""
    packages = pathlib.Path(project["project"]["restore"]["packagesPath"])
    wanted = {f"Microsoft.NETCore.App.Runtime.{rid}".lower(), f"Microsoft.AspNetCore.App.Runtime.{rid}".lower()}
    found = set()
    for framework in project["project"]["frameworks"].values():
        for pack in framework.get("downloadDependencies") or []:
            name = pack["name"].lower()
            if name not in wanted:
                continue
            version = pack["version"].strip("[]() ").split(",")[0].strip()
            folder = packages / name / version
            files = {f.name.lower(): f for f in folder.iterdir()} if folder.is_dir() else {}
            for kind in ("license.txt", "third-party-notices.txt"):
                if kind not in files:
                    fail(f"{folder} has no {kind}.")
                copy(files[kind], out / "dotnet" / f"{pack['name']}-{version}-{kind.upper()}")
            found.add(name)
    if found != wanted:
        fail(f"the runtime packs were not found in the publish: {', '.join(sorted(wanted - found))}.")


def nuget_packages(project):
    """Every package of the program, with its license. A license with no text in licenses/spdx stops the build."""
    packages = pathlib.Path(project["project"]["restore"]["packagesPath"])
    lines = ["Packages contained in the program (positiverate), each with its license.", ""]
    for key, library in sorted(project["libraries"].items()):
        if library["type"] != "package":
            continue
        folder = packages / library["path"]
        nuspec = next(folder.glob("*.nuspec"), None)
        if nuspec is None:
            fail(f"{folder} has no nuspec.")
        meta = {re.sub(r"\{.*\}", "", e.tag): e for e in ET.parse(nuspec).getroot()[0]}
        value = lambda name: (meta[name].text or "").strip() if name in meta else ""
        license_ = meta.get("license")
        if license_ is None:
            fail(f"the package {key} states no license. Add it by hand to packaging/legal and to this script.")
        if license_.get("type") == "file":
            target = f"{value('id')}-{pathlib.Path(license_.text).name}"
            copy(folder / license_.text, out / "nuget" / target)
            stated = f"see licenses/nuget/{target}"
        else:
            for part in re.split(r"\s+(?:AND|OR|WITH)\s+|[()]", license_.text):
                if part.strip() and not (legal / "licenses" / "spdx" / f"{part.strip()}.txt").is_file():
                    fail(f"the package {key} is under {part.strip()}, and packaging/legal/licenses/spdx/{part.strip()}.txt does not exist. Read the license, then add its text there.")
            stated = f"{license_.text}: see licenses/spdx/"
        lines += [f"{value('id')} {value('version')}", f"    License:   {stated}"]
        for label, name in (("Authors", "authors"), ("Copyright", "copyright"), ("Project", "projectUrl")):
            if value(name):
                lines.append(f"    {label + ':':<10} {value(name)}")
        lines.append("")
    (out / "nuget").mkdir(parents=True, exist_ok=True)
    (out / "nuget" / "PACKAGES.txt").write_text("\n".join(lines), encoding="utf-8")


def web_packages():
    """Angular's own list, plus any package of the web app that it left out (it skips a package without a license file)."""
    listed = root / "web" / "dist" / "web" / "3rdpartylicenses.txt"
    if not listed.is_file():
        fail(f"{listed} is missing: the web app must be built for production.")
    text = listed.read_text(encoding="utf-8")
    modules = root / "web" / "node_modules"
    for name in json.loads((root / "web" / "package.json").read_text(encoding="utf-8"))["dependencies"]:
        if f"Package: {name}\n" in text or name.startswith("@types/"):
            continue
        package = json.loads((modules / name / "package.json").read_text(encoding="utf-8"))
        license_ = package.get("license")
        if not isinstance(license_, str):
            fail(f"the web package {name} states no license.")
        author = package.get("author")
        author = author.get("name") if isinstance(author, dict) else author
        own = next((f for f in sorted((modules / name).iterdir()) if f.is_file() and re.match(r"(?i)licen[sc]e", f.name)), None)
        spdx = legal / "licenses" / "spdx" / f"{license_}.txt"
        if own is None and not spdx.is_file():
            fail(f"the web package {name} is under {license_} and carries no license file. Add packaging/legal/licenses/spdx/{license_}.txt.")
        body = own.read_text(encoding="utf-8") if own else f"Copyright (c) {author or 'the authors of ' + name}\n\n{spdx.read_text(encoding='utf-8')}"
        text += f"\n{'-' * 80}\nPackage: {name}\nLicense: \"{license_}\"\n\n{body}\n"
    (out / "web").mkdir(parents=True, exist_ok=True)
    (out / "web" / "3rdpartylicenses.txt").write_text(text, encoding="utf-8")


def check():
    """What the notices promise must be in the bundle, and nothing under the GPL may ship without its license."""
    notices = (bundle / "THIRD-PARTY-NOTICES.txt").read_text(encoding="utf-8")
    promised = set(re.findall(r"(?<![\w/.])((?:licenses|web/models)/[\w./+-]*\w)", notices))
    promised |= {"LICENSE.txt", "licenses/spdx/MIT.txt", "licenses/spdx/Apache-2.0.txt"}
    for name in sorted(promised):
        path = bundle / name
        if not path.exists() or (path.is_file() and path.stat().st_size == 0):
            fail(f"{name} is named in the notices and is not in the bundle.")
    model = bundle / "web" / "models" / "c172p"
    if (model / "c172p.glb").is_file():
        for name in ("LICENSE.txt", "README.md"):
            if not (model / name).is_file():
                fail(f"the Cessna model ships without its {name}.")
    if (bundle / "tools").exists():
        fail("the bundle has a tools folder. Piper is under the GPL and is not shipped: the notices do not cover it.")
    settings = json.loads((bundle / "appsettings.json").read_text(encoding="utf-8"))["Speech"]
    fallback = bundle / settings["PackDir"] / settings["FallbackVoice"]
    spoken = json.loads((fallback / "pack.json").read_text(encoding="utf-8"))["lines"] if (fallback / "pack.json").is_file() else {}
    silent = [name for name in spoken if not (fallback / f"{name}.mp3").is_file() and not (fallback / f"{name}.opus").is_file()]
    if not spoken or silent:
        fail(f"the fallback voice in {fallback} is missing or has lines without audio ({len(silent)}).")


own_license_and_notices()
project = assets()
dotnet_runtime(project)
nuget_packages(project)
web_packages()
check()
