---
paths:
  - "src/PositiveRate.Server/**"
  - "tests/PositiveRate.Server.Tests/**"
---

# The server

- **Endpoints only translate HTTP.** A file in `Api/` reads the request, calls one service, and returns its answer. No store, session, or rule lives there.
- **`FlightSession` owns its lock.** Nothing outside reaches its state. Samples go in through `Take`, the student's requests through its methods, and pages read `Snapshot()`. `ActiveAttempt` is the recording inside it and is called only by its session.
- **`FlightRecorder.Take` runs for every sample under the session's lock**, ten times a second, with the prompts waiting on it. It stays an append and a count.
- **Never keep anything of a course in a field of a service.** Courses can change while the school runs (`CourseLibrary.Reload` swaps one immutable `Contents`), so ask the library on every request. Nothing changes the courses while a recording runs (`LiveFlights.AnyRecording`, 409).
- **A grade is never replaced from telemetry that does not cover its recording** (`AttemptSamples.Cover`): a backup may have left the telemetry out, and the pass must stand.
- **A new table goes into `SqliteBackupStore.Tables`** with which of its rows are the student's, or it is neither backed up nor restored (`BackupTests` fails until it is).
- **A problem report leaves only on the student's press**, to `Reports:Address` and nowhere else (`ReportSender` follows no redirect). Nothing is sent in the background, and a refusal says to save the file.
- **A problem report carries only what was chosen for it** (`ProblemReports`): one recording's rows (`SqliteBackupStore.OfRecordings`), its stretch of each flight, its course without audio. Never preferences, the logbook, or exams. A new table with rows of a recording is added there too. What a report holds is listed in `dev/reports/README.md`.
- **No path on disk is ever set from a page.** The school has no login. The extra course folder and Piper's paths come from configuration only.
- Ids of exercises, lessons, and exams mean something only within a course. Services take `(courseId, exerciseId)` and the API is under `/api/courses/{courseId}/`. A recording is reached by its own id.
- Stores are small SQLite classes over `SqliteDatabase`, which alone knows connections, parameters, and migrations.
- `EngineDescription` (`/api/engine`) must name everything a course file can hold, because the constructor's forms are made from it. A fixed choice is an enum, so the description lists it.
- The required hours in the logbook are the pilot's, not a course's: each different requirement is shown once (`LoggedRequirements`).
- A test that adds, replaces, or removes a course gives its school a copy of the courses (`TestSchool.CopyOfCourses`). Tests never look for a Piper on the machine.
