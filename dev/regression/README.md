# Regression tools

## What the tests need

`dotnet test PositiveRate.slnx` needs nothing from `data/`. It replays the recorded flights in `tests/fixtures/recordings/` and compares their grades with `tests/fixtures/grades` and `grade-hashes.json`.

## Comparing two builds on real data

For a refactor that must change nothing, compare what two builds answer on the same data folder. Keep a copy of a `data/` folder with real flights in `kept-data/<name>/` (ignored by git). A school writes to its data folder, so never run one on the kept copy itself: copy it first.

```sh
cp -a dev/regression/kept-data/<name> /tmp/data-copy
dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:4327 --Storage:DataDir=/tmp/data-copy --Connector:Enabled=false
BASE=http://localhost:4327 node dev/regression/capture.mjs /tmp/data-copy/school.db /tmp/out
```

Do the same with the other build on a fresh copy, then `diff` the two `answers.tsv`. No difference means the debrief, replay, series, comparison, logbook, and terrain answers are byte for byte the same. After a deliberate change to a course or the grader, differences are expected.

## Making a test fixture from a kept flight

Find the recording and its stretch of the flight:

```sh
sqlite3 -readonly dev/regression/kept-data/<name>/school.db \
  "select id, exercise_id, flight_id, start_sim_s, end_sim_s, json_extract(grade_json,'$.passed') from attempts where exercise_id='stall-recovery'"
```

The samples are the lines of `telemetry/<flight_id>.jsonl.gz` after the header line whose `simTimeS` lies between `start_sim_s` and `end_sim_s`. Write them to `tests/fixtures/recordings/<name>.jsonl.gz`, add the entry to `index.json` (`course` when the exercise is not in First Solo), then run `UPDATE_SNAPSHOTS=1 dotnet test` and review the new grade.

## The tools

- `feed.mjs <checkout>`: feeds every fixture to a temporary school as a connector and a student would. A fixture of a course the school has not got is passed over.
- `capture.mjs <school.db> <out>`: writes down every reading answer for every recording in a database.
