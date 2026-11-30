---
paths:
  - "packaging/**"
  - "src/PositiveRate.Host/**"
  - "CHANGELOG.md"
  - ".github/**"
  - "compose.yml"
---

# Releases

How a release is built and published: `docs/releasing.md`.

- **Write every change a user would notice into `CHANGELOG.md` under "Unreleased"** as it is done, in plain words for a pilot.
- **A release is a decision, never a side effect.** `packaging/VERSION` changes only when asked, with the `release` skill: the push that carries a new version publishes it.
- **The pipeline builds what is published** (`.github/workflows/deploy.yml`), from the pushed commit. Nothing is uploaded from a working tree except a course into the catalog, which needs the recordings that are not in git.
- **A published version is never built again.** A fix is a new version.
- What the workflow does stays in scripts a checkout can run (`packaging/`, `site/`); the workflow only calls them.
- A release comes twice for each system: the school alone, and with the courses of `packaging/SHIPPED-COURSES`. A school must work with no course installed and no courses folder.
- **A release is trimmed.** A new project the host references is added to `TrimmerRootAssembly` in `PositiveRate.Host.csproj`, or reflection over its types fails only in a release. Tests cannot see this: the release build's run on the fixture flights does.
- No download contains Piper. The build speaks every line with Piper and ships the audio as the fallback pack.
- **When what is shipped changes, the notices change with it** (`packaging/legal/`). A new package with a license already in `licenses/spdx/` needs nothing. One with conditions beyond keeping a notice (GPL, LGPL, MPL, non-commercial) needs its own entry in `THIRD-PARTY-NOTICES.txt`.
- Any file made by someone else (image, sound, font, model) needs a license that allows passing it on, and a line in the notices.
- The GPL source archive (`positiverate-<version>-gpl-sources.tar.gz`) is published in the same place as the downloads: the build names it `positiverate-*` so that it goes wherever they go.
