# Positive Rate

A flight school for X-Plane 12: a student reads a briefing, flies a lesson in the sim with an instructor calling each step, and gets a graded debrief. C# on .NET 11 (connector, server, grader), an Angular web app served by the same server, telemetry from X-Plane's web API. Local-only with no login, built so a hosted server stays possible.

## Commands

| | |
|---|---|
| Run | `./start.sh`, then http://localhost:4300. `./restart.sh` when one is running; `--no-web` skips the web build |
| Test (.NET) | `dotnet test PositiveRate.slnx` |
| Test (web, in `web/`) | `npm run lint && npx ng test --watch=false` |
| Build the web app (in `web/`) | `npx ng build` (the school), `npm run build:site` (the website) |
| Regenerate pinned grades and API types | `UPDATE_SNAPSHOTS=1 dotnet test PositiveRate.slnx`, then review the diff |

- `./start.sh` and `./restart.sh` never return. Run them in the background and wait for `/api/live` to answer.
- After a change to C# or a course, rebuild and restart the school. A web change needs only `npx ng build`. Never restart while a recording is running.
- Build from the real path (`cd "$(pwd -P)"`): through a symlink `.editorconfig` stops matching and the analyzers fail the build.

## Commits and deployment

- **Work is implemented in the working tree and committed afterwards**, when I ask, with the `split` skill: feature branches of small commits that each pass the tests. Never commit while implementing.
- **Commits are GPG-signed**, and I enter the passphrase. Never bypass signing. No co-author or tool lines in a message.
- **Never merge or push to `main`: every push there is checked, built, and deployed** (`.github/workflows/deploy.yml`), the school's website and the checklists app alike. Nothing is deployed from a working tree.
- **A deployment is not a release.** A release is a push that names a new version in `packaging/VERSION`: the downloads are then built and published too. Prepare one only when I ask, with the `release` skill.

## Map

| Path | What |
|---|---|
| `src/PositiveRate.*` | `Protocol`, `Connector`, `Grader`, `Recording`, `Replay`, `Exams`, `Courses`, `Publishing`, `Publish`, `Authoring`, `Server`, `Host`, `Site` |
| `tests/` | One test project per source project; `fixtures/` holds recorded flights and their pinned grades |
| `web/projects/` | `school` (the app), `site` (public website), `ui` (shared styles), `replay`, `charts`, `authoring` |
| `courses/<id>/` | A course as data: `positive-rate-ppl` (First Solo), `positive-rate-ppl-navigation` (Navigation), `positive-rate-ifr` (Instrument flying), `positive-rate-ppl-extreme` (Extreme conditions) |
| `drafts/` | Unfinished course material; the school does not read it |
| `checklists/` | The checklists app, https://checklists.typingrealm.org: a workspace of its own that imports nothing from the rest and may move to its own repository. Its `CLAUDE.md` is the guide there |
| `packaging/`, `site/`, `compose.yml` | Release build; the website's images and its deployment |
| `dev/` | Headless-browser tools, the sim test pilot, voice and regression tools |
| `docs/` | Architecture, development, courses, voices, releasing |
| `data/`, `tools/`, `release/` | Generated, not in git |

## Always

- **This is flight training.** Write like a ground instructor: correct terminology and phraseology, FAA regulations and airspace by default. Never dismiss something as "just a sim".
- **Be accurate.** Name the source for a limit. When a course figure differs from the POH, give both. Mark uncertainty; never invent a number.
- **Never copy another course's text, and never tie a lesson to a place.** Outside material is linked from a study lesson, in our own words.
- **Text a user reads sounds like its maker wrote it**: the website, the app's labels, course and release texts. No third person about the author, no internal state ("not flown", "unverified"), no sentence that narrates the page. When unsure, delete.
- **Code comments say why, never what.** No dates, history, or names of people in code.
- **A change is finished when everything that showed the old thing is updated**: labels, the website's wording and its pictures (`web/projects/site/public/shots`), course texts, docs, rules, tests, dev scripts. Search the whole repository.
- **A change a pilot would notice goes into `CHANGELOG.md` under "Unreleased"**, in plain words.
- **Nothing generated or downloaded goes into git**: no audio, builds, or tools.
- **Never record voice audio unless asked** (it costs money), and never read the ElevenLabs key.

## Terms

| Term | Meaning |
|---|---|
| Stage, section | A course is stages; a stage is sections of two to five lessons |
| Study lesson | Sends the student to outside material; ticked by hand |
| Flown lesson | A lesson with an **exercise**, the file that says how it is graded |
| Milestone | The last lesson of a stage; may carry the stage's **exam** |
| Part | One piece of an exercise, flown and graded alone. A lesson passes when every part is passed in one recording |
| Task, step, check | A part is tasks; a task is steps (called by the instructor, with targets and a hold) and checks (what is graded) |
| Entry | The state a part starts from (`level`, `slow-clean`, `climb-vy`, ...), held 10 s unscored, then a 5 s pause |
| Recording, sitting, try | A recording is what the student starts and ends; continuing it later adds a sitting; a try is one go at a part |
| Try flow | Every try is graded. Its score is said and the next starts by itself: the same part after a fail, the next after a pass, one mastery level up once the lesson is passed |
| Cue | The instructor naming a missed target and which way to correct |
| Mastery level | 1 to 5 above a pass, each with tighter limits |
| Strictness, slip | The profile that scales limits; a slip is a short excused lapse in a hold |
| Set up | The connector placing the aircraft. It never touches the weather |
| Drill | A Practice tab exercise: one movement, graded every try, started again by itself |
| Overlay | The floating in-flight view laid over X-Plane |
| REP | Reality Expansion Pack, a C172 add-on whose datarefs sometimes differ from X-Plane's |

## Rules by area

`.claude/rules/` loads the matching file when you read files under its paths:

| Rule | Covers |
|---|---|
| `architecture.md` | The boundaries between projects, what is kept for good, snapshots, changing the sim |
| `server.md` | Endpoints, sessions, services, storage |
| `courses-code.md` | Reading, installing, and publishing courses; the catalog client |
| `speech.md` | Where a line's sound comes from; recording |
| `authoring.md` | The course constructor |
| `web.md` | The web workspace, pages, components, SCSS |
| `site.md` | The public website and what it must state |
| `syllabus.md` | Writing lessons, exercises, and prompts |
| `release.md` | Releases, the pipeline, the changelog, license notices |

Skills: `test-school` covers running the app, screenshots, driving pages, and flying in the real sim; `split` turns finished work into commits; `release` prepares a new version.

Keep this file short: a rule for one area goes into its file in `.claude/rules/`, a procedure into a skill or `docs/`.
