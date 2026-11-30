# Positive Rate

A flight school for X-Plane 12. It teaches the Private Pilot syllabus in a Cessna 172, one lesson at a time: you get a short briefing, fly the lesson with an instructor calling each step, and get a graded debrief with charts and a 3D replay.

![The in-flight overlay over X-Plane](web/projects/site/public/shots/overlay-sim.webp)

It runs on your own computer, beside the sim, with no account and no plugin. Downloads and documentation for pilots are at [positiverate.typingrealm.org](https://positiverate.typingrealm.org).

I fly a steam-gauge C172 in X-Plane on Linux and wanted to work through a private pilot course properly, graded, in the sim I already use. That is what this is. The first course, **C172 PPL: First Solo**, goes from the effects of the controls to the first solo in seven stages. **C172 PPL: Visual navigation** goes on after the solo: ground operations by flow and checklist, routes found by landmark, heading, and clock, and a solo cross-country to another airport. **C172 PPL: Extreme conditions** adds a short field, an engine failure after takeoff, and crosswind landings.

This is practice in a flight simulator. It is not approved flight training, and no time logged in it counts toward a pilot certificate.

Positive Rate is an independent project, not affiliated with or endorsed by Navigraph or Laminar Research.

![A debrief with the 3D replay](web/projects/site/public/shots/debrief.webp)

## Run it from source

You need X-Plane 12.1.1 or newer, the .NET 11 SDK (pinned in `global.json`), and Node 24.

```
./start.sh
```

Then open http://localhost:4300 and load a flight in X-Plane. `./start.sh --no-web` skips rebuilding the web app, and `./restart.sh` rebuilds and restarts a school that is already running.

A checkout has no audio in it, so the instructor speaks with your browser's own voice. [docs/voices.md](docs/voices.md) says how to get a better one.

## How it is built

```
X-Plane ──datarefs──▶ Connector ──telemetry over WebSocket──▶ Server ◀──▶ Web app
```

The connector is the only code that touches the sim. The grader is a pure function of telemetry, so a live flight and a recording of it get the same grade, and every flight is kept so it can be graded again when an exercise improves. A course is a folder of JSON: the school holds no lesson content of its own.

| Folder | What it is |
|---|---|
| `src/` | The C# projects: protocol, connector, grader, recording, replay, courses, server, and the tools around them |
| `web/` | The Angular workspace: the school's app, the public website, and the replay and chart libraries |
| `courses/` | The courses, as data |
| `drafts/` | Unfinished course material that the school does not read |
| `tests/` | Tests for each project, with real recorded flights and their expected grades |
| `packaging/`, `site/`, `compose.yml` | How a release is built and how the website is deployed |
| `dev/` | Tools for driving the app in a headless browser and in the real sim |

More in [docs/](docs):

- [architecture.md](docs/architecture.md): the projects and the boundaries between them
- [development.md](docs/development.md): tests, snapshots, the web workspace, troubleshooting
- [courses.md](docs/courses.md): how a course is written
- [voices.md](docs/voices.md): how the instructor gets its voice
- [releasing.md](docs/releasing.md): deployment, releases, the catalog, the website

## Working on it with Claude

I build this with [Claude Code](https://claude.com/claude-code). `CLAUDE.md` and `.claude/` hold the project's rules and are part of the repository: they are the quickest way to learn what must not be broken.

## License

MIT, see [LICENSE](LICENSE).

One exception: the aircraft model of the 3D replay, in `web/projects/replay/public/models/c172p/`, comes from FlightGear's Cessna 172P and is under the GNU General Public License, version 2 or later. The app works without it. What a release download adds on top is listed in [docs/releasing.md](docs/releasing.md).
