# Architecture

```
X-Plane ──datarefs──▶ Connector ──telemetry over WebSocket──▶ Server ◀──▶ Web app
```

Three parts, kept apart even though a local install runs them in one process:

- The **connector** talks to X-Plane's built-in web API (`ws://localhost:8086`, X-Plane 12.1.1 and newer), turns datarefs into the school's own telemetry format, and sends it to a server URL. It is the only code that touches the sim.
- The **server** takes in telemetry, follows recordings, grades, stores flights, reads courses, and serves the API and the web app.
- The **web app** talks only to the server.

The connector and the server meet only over a versioned protocol, so the server can later run on another machine by changing a URL.

## Projects

| Project | What it does | References |
|---|---|---|
| `PositiveRate.Protocol` | The telemetry format (about 270 fields in fixed units) and the messages between connector and server | nothing |
| `PositiveRate.Connector` | Reads X-Plane and translates datarefs (`XPlaneTelemetryMap`); places the aircraft, sets weather, fails systems | Protocol |
| `PositiveRate.Grader` | Grades telemetry against an exercise. Deterministic and free of I/O | Protocol |
| `PositiveRate.Recording` | A flight's telemetry on disk: the file, the recorder, reading a stretch back | Protocol |
| `PositiveRate.Replay` | Turns a stretch of telemetry into what the 3D replay and the charts show; keeps the sim's terrain | Protocol |
| `PositiveRate.Exams` | Written exams: questions, grading, reading an exam from JSON | nothing |
| `PositiveRate.Courses` | Reads and checks a course folder, packs and unpacks course archives, the catalog's index, what a course's voice is made of | Grader, Exams |
| `PositiveRate.Publishing` | Publishes a course into a catalog folder. A library with no console in it | Courses |
| `PositiveRate.Publish` | The command-line tool for it, `positiverate-publish` | Publishing |
| `PositiveRate.Authoring` | The course constructor's backend: drafts, trying a course in the school, exporting | Courses |
| `PositiveRate.Server` | The school: puts the modules together, takes in telemetry, follows recordings, stores flights and grades, serves the API | all but Connector and Publishing |
| `PositiveRate.Host` | Runs the server and the connector together for a local install | Server, Connector |
| `PositiveRate.Site` | The public website's host: the prerendered site, the catalog as plain files, a health check | nothing |

The gatherer (`Recording`), the replay, and the grader know nothing of the school or of each other. Lessons use them; a tool without courses could be put together from the same three.

## Decisions that shape the code

**The grader is pure.** It takes telemetry and an exercise and returns a grade. The same code runs live and on a recording, so the grade a student sees in flight is the grade the debrief shows.

**Raw telemetry is always kept**, one gzip file per flight, and every grade records the exercise version and grader version that produced it. When an exercise or the grader improves, any flight can be graded again. A flight's file format and the names of telemetry fields are therefore never changed, only added to.

**Telemetry is aircraft-neutral; exercises are not.** The protocol carries a fixed set of fields. A field an aircraft does not provide is unknown, and a check on it reads "not checked", not failed. An exercise is written for one aircraft and uses that aircraft's numbers; another aircraft is another course.

**A course is data.** A folder of JSON (the syllabus, lessons, exercises, exams, checklists, reference pages) and optionally its voices. The school reads every course folder at start and again when one is added or removed. A course with a mistake is refused with a reason and the school runs without it. A course cannot run code.

**The school changes the sim only when asked.** Placing the aircraft, setting the weather, and failing a system are three separate requests, each behind its own button and its own permission in the connector. The server can send the connector only a fixed list of messages.

**Local first, hosted possible.** There is no login. The school listens on its own computer alone by default; told to listen on the network (`Urls`), it answers every device there so a tablet can follow a flight. Every record still carries a user id, storage sits behind interfaces, and nothing hard-codes localhost.

## The web workspace

`web/projects` holds six projects:

- `school`: the school's app.
- `site`: the public website.
- `ui`: the styles and brand both share.
- `replay` and `charts`: the 3D flight replay and the charts, as libraries that are given everything as inputs and know nothing of the school.
- `authoring`: the course constructor's pages.

The school's app holds no course content. Its API types are generated from the server's C# records.

The rules that keep these boundaries are in `.claude/rules/`, and lint and the build enforce most of them.
