# Releasing

## Deploying

**Every push to `main` is deployed** by `.github/workflows/deploy.yml`: it runs the tests of the .NET solution and of the web workspace and builds both web apps, builds the website's two images and pushes them to the GitHub container registry, then tells the server over ssh which commit to run. The checklists app (`checklists/`, its own workspace) is checked, built into a third image, and deployed by the same run (`checklists/docs/deployment.md`). The server checks the repository out at that commit and runs `compose.yml` with the images of that commit. A pull request is only checked. Nothing is deployed from a working tree.

The ssh details are secrets of the GitHub repository. Everything else is in `compose.yml`.

## A release

**A deployment is not a release.** A push that leaves `packaging/VERSION` as it was changes the website quietly.

**A release is a push that names a new version in `packaging/VERSION`.** The pipeline finds no GitHub release `v<version>`, so before it builds the images it:

1. runs `packaging/build-release.sh`, with the shipped courses taken from the live catalog (below);
2. publishes the GitHub release `v<version>`, tagged at the pushed commit: every download, the GPL source archive, `SHA256SUMS`, and `release.json`. Its notes are the version's section of `CHANGELOG.md`.

Then, as on every push, the site's image is built with the Download page made from that release's `release.json` (`site/release-page.mjs`), and a second image takes its `SHA256SUMS`. At deployment that image runs first (`site/downloads`): it mirrors the release's files from GitHub into the folder the site serves as `/downloads/`, checks each against its checksum, and only then is the site replaced. So the page never names a file the site does not have, and a release already mirrored costs a deployment a second.

A published version is never built again: a push with the same version only deploys. To fix a release, release the next version.

**When the release job fails, nothing is published and the site stays as it was.** Fix the cause and push again with the same version: the job starts over. What makes that safe:

- The release is a draft until every file is uploaded, and only then shown. An upload cut short leaves a draft, which the next run removes and makes again.
- Everything the build downloads and then runs or ships has its SHA-256 in `packaging/build-release.sh`, and is taken from an address that names a version or a commit, never a branch. A download that differs stops the build with the file's name. To move to a newer file, change its address and its checksum together.
- Downloads, the catalog, and the deployment's mirror of the release are tried again on a failed connection.
- If the catalog does not list a shipped course in the version its manifest names, the build stops at its first step, saying so: run `./upload-catalog.sh` and push again.

To prepare one (the `release` skill does this):

1. Write what changed for pilots under "Unreleased" in `CHANGELOG.md` as the work is done. For the release, rename "Unreleased" to it (`## Beta 0.6 (date)`) with a fresh empty "Unreleased" above.
2. Set `packaging/VERSION` (`0.6.0-beta` is said "Beta 0.6").
3. Raise `version` in the `manifest.json` of every course that changed, and publish those courses to the catalog first (below).
4. Push.

**Recorded voices are not in git**, so the pipeline cannot pack a course from `courses/`. It takes each course of `packaging/SHIPPED-COURSES` from the catalog at `https://positiverate.typingrealm.org/catalog/`, in exactly the version its manifest names (`packaging/course-from-catalog.mjs`), and stops when the catalog does not list it. A course is therefore published before the release that ships it.

## The build

`packaging/build-release.sh [version]` also runs in a checkout, to try a build: it writes into `release/`, replacing the files of an earlier build there. With the recordings on disk it packs the shipped courses from `courses/`; `COURSES_FROM_CATALOG=<catalog address>` makes it take them from a catalog as the pipeline does.

`build-release.sh` builds self-contained downloads for Windows, Linux, and macOS (Apple silicon and Intel) from Linux. It needs `node`, `lame`, `curl`, and `ffmpeg` with libopus. Each system comes twice: the school alone, and the school with the courses named in `packaging/SHIPPED-COURSES`. For Linux it also packs an AppImage, which keeps the student's data in `~/.local/share/positiverate`. Last it writes `SHA256SUMS` and `release.json`, the list the website's Download page is made from (`packaging/release-list.mjs`).

What the build does on the way:

- The program is trimmed to what the school uses of .NET, and the trimmed Linux program is run on the fixture flights before it is packed.
- Every spoken line is turned into Opus.
- No download contains Piper. The build speaks every line with Piper on the build machine and ships the audio as the fallback voice pack.
- Each download gets a `LICENSE.txt`, a `THIRD-PARTY-NOTICES.txt`, and a `licenses/` folder (`packaging/licenses.py`). The build stops when anything the notices name is missing or a package has a license whose text is not in `packaging/legal/licenses/spdx/`.
- It writes `positiverate-<version>-gpl-sources.tar.gz`. **That file is published in the same place as the downloads**: the GPL part in them may not be passed on without its source.

The recorded audio of a release comes from the course folders of the machine that published the course, by way of the catalog. It is not in git.

## The course catalog

A catalog is a folder of static files: `index.json` and one archive per published version of a course. A release reads the one at `https://positiverate.typingrealm.org/catalog/`; a checkout has none (`Catalog:Address` is empty).

```
dotnet run --project src/PositiveRate.Publish -- publish courses/positive-rate-ppl --catalog <folder> --official
dotnet run --project src/PositiveRate.Publish -- list --catalog <folder>
dotnet run --project src/PositiveRate.Publish -- unpublish <course id> <version> --catalog <folder>
```

`publish` reads the course exactly as a school does and takes only a new course or a version above the published one, so raise `version` in `manifest.json` first. It keeps the course's own voices and speaks every other line with Piper into the package's `voice-fallback/` folder, caching what it has spoken. It exits with 0 when done, 1 when the course was refused, 2 when the command was not understood.

`./upload-catalog.sh` does all of it for the website. It publishes every finished course of `courses/` into `release/catalog` (`packaging/publish-catalog.sh`), asking first about a version the catalog does not hold yet and passing over the others; copies that folder to the server (`node site/catalog-up.mjs release/catalog`), where the site serves it at once; and checks that the site answers with the same index. It is run by hand, on the machine that has the recordings: publishing a course is the one thing no pipeline does.

To try a catalog locally, publish into a folder, serve it (`python3 -m http.server 8177 --bind 127.0.0.1`), and start a school with `--Catalog:Address=http://localhost:8177/`.

## The website

Pages are in `web/projects/site/src/app/pages`, listed in `src/app/pages.ts`.

```
cd web && npm run build:site            # the static site, into web/dist/site/browser
dotnet run --project src/PositiveRate.Site   # serves it at http://localhost:4310
node dev/browser/site.mjs <folder>      # screenshots of every page, and what is wrong with them
node dev/browser/site-pictures.mjs <folder>   # retake the pictures of the school that the site shows
```

`web/projects/site/src/app/release.ts` offers no release in a checkout. To see the Download page as it is published, run `node site/release-page.mjs <release.json>` with the list of a built or published release, and do not commit the result.

To try the images, `TAG=trial docker compose build` after a build has left `release/SHA256SUMS`.

## The server

`compose.yml` runs two services from the commit's images: the site, and the one that mirrors the downloads and ends. The site joins the reverse proxy's network, which reaches it as `http://positiverate:8080`, terminates HTTPS, and compresses.

Everything that outlives a deployment is in three folders beside the checkout, which are mounted into them and must exist with these owners before the first deployment:

| Folder | Holds | Written by |
|---|---|---|
| `/data/tyr/prod/positiverate/data/catalog` | The course catalog | `site/catalog-up.mjs`, over ssh |
| `/data/tyr/prod/positiverate/data/downloads` | The releases' files | The mirror, as user 10001 |
| `/data/tyr/prod/positiverate/data/reports` | Problem reports that schools send | The site, as user 1654 |

Nothing is deleted from them by a deployment: an older release and a withdrawn course archive stay, unlisted, until removed by hand.

`node site/reports-down.mjs` fetches the problem reports (`dev/reports/README.md`). Both scripts reach the server as the ssh alias `tyrmain` (`DEPLOY_HOST`).

## What a download contains beyond this repository

The .NET runtime, the web app's libraries and fonts, and audio of every line made with a Piper voice that was trained on a dataset under CC BY-NC-SA 4.0 (free of charge only). Piper itself, which is linked with eSpeak NG (GPL version 3 or later), is deliberately not shipped.

When what is shipped changes, the notices change with it:

- **A new NuGet or npm package:** nothing to do if its license is already in `spdx/`; otherwise the build says which text to add. A license with conditions beyond keeping a notice needs its own entry in `THIRD-PARTY-NOTICES.txt`.
- **Another Piper voice:** change its address in `build-release.sh`, the model card in `packaging/legal/licenses/`, and the voices section of the notices. Read the license of the data it was trained on first.
- **A rebuilt aircraft model:** change `c172p_commit` and the list of files in `build-release.sh`.
- **Any other file made by someone else:** it needs a license that allows passing it on, and a line in the notices.
