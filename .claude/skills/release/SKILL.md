---
name: release
description: Prepare a new version of Positive Rate (the version, the changelog's section, and the versions of changed courses). Use only when explicitly asked for a new version or a release, never for an ordinary change.
---

# Releasing a new version

A release is a push to `main` that names a new version in `packaging/VERSION`: the pipeline builds the downloads, publishes them as the GitHub release `v<version>`, and deploys the website that offers them. Background is in `docs/releasing.md`. Your part is to prepare that push; I commit and push.

1. Gather what changed since the last release: "Unreleased" in `CHANGELOG.md` first, then `git log` since the commit that set the current version, and the working tree's diff. Add a line for anything a pilot would notice that has none, and reword lines that are not in plain words for a pilot: the Download page shows them.
2. Pick the version: increment the middle number of `packaging/VERSION` (`0.5.0-beta` is followed by `0.6.0-beta`, `0.9.0-beta` by `0.10.0-beta`). It is said "Beta 0.6".
3. In `CHANGELOG.md`, rename "Unreleased" to the release with today's date (`## Beta 0.6 (2026-01-31)`) and put a fresh, empty "Unreleased" above it.
4. Set `packaging/VERSION`.
5. **Courses.** For every course of `courses/` that changed since its `version` was last raised (`git log -- courses/<id>`), raise `version` in its `manifest.json`: a catalog never takes the same version twice.
6. **The catalog comes first.** The pipeline takes the courses of `packaging/SHIPPED-COURSES` from the live catalog, in the version their manifests name, because recorded voices are not in git. If such a course got a new version, tell me that it must be published before the push (`./upload-catalog.sh`), and do not run it yourself unless I say so: it speaks lines and changes the live site.
7. Make everything that shows the old state true of the release: the website's wording and its pictures, `packaging/README.txt`, the docs.
8. Run `dotnet test PositiveRate.slnx`, and in `web/`: `npm run lint`, `npx ng test --watch=false`, `npx ng build`, and `npm run build:site`.
9. Say that it is ready to push, that the push will publish the downloads for everyone, and whether the catalog still waits for a course. Commit or push only when asked. The release is its own last commit: the version, the changelog's section, and the courses' versions.
