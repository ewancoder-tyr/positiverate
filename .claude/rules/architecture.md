---
paths:
  - "src/**"
  - "tests/**"
  - "PositiveRate.slnx"
---

# Architecture

Three parts, kept apart even when they run in one process:

- **Connector** (`PositiveRate.Connector`): the only code that talks to X-Plane. Turns datarefs into our telemetry format and sends it to a server URL.
- **Server** (`PositiveRate.Server`): ingest, grading, courses, storage, API. Minimal ASP.NET Core APIs only: no MVC, Razor, or Blazor.
- **Web app** (`web/`): talks only to the server.

## Boundaries that keep a hosted server possible

Don't break these for short-term convenience.

1. The server never talks to X-Plane.
2. Connector and server speak a versioned protocol over a real WebSocket, in local mode too. The connector references `PositiveRate.Protocol` and never the server. The protocol carries our own fields in fixed units, not dataref names.
3. The grader is a pure function of telemetry: the same code live and on a recording, no I/O.
4. No per-flight state in globals. Live state is keyed by flight session.
5. Every record has a `user_id`. Auth sits behind one switch, and access checks live in one place (`Access.Owned`).
6. Storage sits behind interfaces: relational data (`IFlightStore`, `IAttemptStore`, ...), telemetry files (`ITelemetryStore`), terrain (`ITerrainStore`).
7. Raw telemetry is always kept. A grade records the exercise and grader versions that produced it, so any flight can be graded again.
8. URLs, ports, paths, and the auth mode come from configuration. Never hard-code localhost.
9. The server can send the connector only a fixed list of messages. The connector decides what may touch the sim.
10. Pause, time acceleration, and teleports are recorded, so logged time stays honest.
11. Telemetry is aircraft-neutral; exercises are not. A field an aircraft can't provide is unknown, and its check reads "not checked", never failed. An exercise names its aircraft and uses that aircraft's own numbers. Another aircraft is another course.

## What may reference what

| Project | References |
|---|---|
| `Protocol`, `Exams` | nothing |
| `Recording`, `Replay`, `Grader`, `Connector` | `Protocol` only |
| `Courses` | `Grader`, `Exams` |
| `Publishing`, `Authoring` | `Courses` |
| `Server` | all of the above except `Connector` and `Publishing` |
| `Host` | `Server`, `Connector` |
| `Publish` | `Publishing`, and `Server` only for `EngineLines` |
| `Site` | nothing |

- `Recording`, `Replay`, and `Grader` never reference each other, the server, ASP.NET, or SQLite. Before adding a reference to one of them, stop: the thing belongs in the server.
- `Recording` and `Replay` hold no word of the school: no attempt, lesson, exercise, course, part, try, or grade in a type, parameter, or file. The server says which stretch of which flight it means and adds what is the school's in `DebriefService` and `ComparisonService`.
- `ReplaySample`, `SeriesPoint`, and `ChartSample` live in `Replay` but are API types, pinned by the contracts snapshot.

## Code structure

- Every class is small enough to read and audit alone. One purpose per class.
- No interface for a service with one implementation. Storage and the current user have interfaces because a second implementation is planned.
- A family of types with a fixed list of kinds is `closed` (`ConnectorMessage`, `ServerMessage`), so a new kind fails the build where it is not handled.
- Comments say why, never what. No dates, no history, no names of people in code.
- Round to one decimal place with `Rounding.ToTenth`, never `Math.Round(value, digits)` or a cast to `decimal`: both changed between .NET versions, and a grade must not depend on the runtime.
- The SDK is pinned in `global.json`, the target framework in `Directory.Build.props`, package versions in `Directory.Packages.props`.

## Things kept for good

- **A flight's file is format 1** (`RecordingHeader.CurrentFormat`: a header line, then one sample a line, gzip). A new telemetry field or header property needs no new number. A new layout raises it, and the reader must still read format 1 (`FlightFileTests`).
- **Telemetry fields are only added.** Recordings are read back by name, so a field is never renamed or given new units.
- **Database migrations are appended** to `Migrations.cs`. A released step is never edited.

## Tests and snapshots

- One test project per source project. `tests/fixtures` holds hand-flown recordings and their pinned grades.
- After a deliberate change to the grader or an API type: `UPDATE_SNAPSHOTS=1 dotnet test PositiveRate.slnx`, then review the diff of `tests/fixtures/grades` and of `web/projects/school/src/app/api/contracts.ts` (generated, never edited by hand). Raise `ExerciseGrader.Version` when grades change.

## Changing the sim

The school changes the sim in four ways: position (`XPlanePositioner`), weather (`XPlaneWeather`), failures (`XPlaneFailures`), a new flight at a lesson's own place (`XPlaneFlightStart`). Each has its own protocol message, its own permission in `ConnectorOptions`, and its own class holding the limits. A new kind of change gets all of these again, not a flag on an old one.

- Placing the aircraft never touches the weather, and the weather never touches the aircraft. A layer of cloud is laid around where the aircraft is: its position is read, never written.
- The server knows no runway. A crosswind goes to the connector as `WindFromRunwayDeg`; the connector finds the runway (`RunwayTracker.InUse`).
- Nothing changes without the student pressing for it. A recording with failures is refused without `AllowFailures`, and the session repairs only what it failed.
- A new flight replaces the one the student has: it is asked for only by an exercise that names a `startPlace`, only with `Confirmed` in the request, and never as part of beginning a lesson.
