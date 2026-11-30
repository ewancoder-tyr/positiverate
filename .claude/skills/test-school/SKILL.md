---
name: test-school
description: How to run, test, and look at the school - headless-browser screenshots and page driving (dev/browser), flying in the real X-Plane sim (dev/sim-pilot), temporary schools fed with fixture recordings, and the end-to-end order. Use before taking screenshots, comparing styles, driving a lesson page, touching the sim, or verifying a change in the running app.
---

# Testing the school

Rules that always hold:

- Test through the real page's buttons (`dev/browser/live.mjs` presses them), not only the API.
- Never touch a real student's progress. Use `pretendStudent` or a temporary school. Tools that record or tick lessons take no school by default: name one with `BASE=`, and the school on port 4300 only with `REAL_SCHOOL=1`.
- Don't restart the real school while a recording is running.
- Pause the sim whenever it isn't being used. Leave it on the ground, brake set, paused, controls released, and say where it is.

## Running

- `./start.sh` builds the web app and runs the host on http://localhost:4300; `./restart.sh` builds first, then replaces the running school. **Both run in the foreground and never return**: run them in the background, then poll `curl -s -o /dev/null -w '%{http_code}' localhost:4300/api/live` until it says 200.
- To stop a school use `pgrep -x positiverate` and `kill <pid>`. `pkill -f PositiveRate.Host` also kills the shell that runs it.
- **A temporary school**, for anything that changes progress or needs recordings:

  ```
  dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:<port> --Storage:DataDir=<tmp> --Connector:Enabled=false --Host:OpenBrowser=false
  ```

  Take a port of your own and check it is free (`ss -ltn`). To fly in the real sim without touching the real logbook, add `--Connector:Enabled=true --Connector:ServerUrl=ws://localhost:<port>/ingest "--Connector:XPlanePath=<X-Plane folder>" --Courses:Dir=<a copy of courses/>` with the real school stopped.
- `dev/regression/feed.mjs <checkout>` feeds every fixture recording to a temporary school; `capture.mjs` writes down every answer of the reading endpoints, to compare two builds byte for byte.

## Tests

`dotnet test PositiveRate.slnx`, and in `web/`: `npm run lint` and `npx ng test --watch=false`. After a deliberate change to the grader or an API type, `UPDATE_SNAPSHOTS=1 dotnet test PositiveRate.slnx` and review the diff.

## The browser (`dev/browser/`)

Headless Chromium driven by `puppeteer-core`; run `npm install` there once.

| Tool | What it does |
|---|---|
| `shots.mjs <dir> [filter] [--all]` | Screenshots every page at desktop and phone width; lists console errors and pages that scroll sideways |
| `diff.mjs <before> <after> <out>` | Compares two sets (take both with `MASK=1`, which blanks the 3D replay) |
| `live.mjs <exerciseId> <dir> <seconds> [pilot]` | Presses Reposition and begin on the real page, follows the recording, ends it |
| `fly.mjs <dir> [exerciseId]` | The in-flight view with a pretend recording |
| `charts.mjs <dir> <attemptId>` | Hovers, zooms, and pans a debrief's charts |
| `devices.mjs <dir>` | Two devices: ticks sync, and taking control makes the other read-only |
| `parts.mjs`, `practice.mjs`, `exam.mjs`, `overlay.mjs`, `checklists.mjs`, `replay.mjs` | One feature each, on a temporary school |
| `report.mjs <dir> <attemptId>` | Makes a problem report through the dialog on a debrief and saves the file; `dev/reports/open.mjs` opens one as a temporary school |
| `constructor.mjs <dir>` | The course constructor's pages |
| `site.mjs <dir>` | Every page of the public website, with broken links and what the prerendered HTML holds |
| `site-pictures.mjs`, `constructor-pictures.mjs` | Retake the pages the website's pictures are cut from |

Things that bite:

- Never wait for the network to go idle: every page holds the live stream open. Wait for `main > :not(router-outlet)` and `document.fonts.ready`.
- Put the app in a known state with `pretendStudent(page, { done, preferences })`. Use a fresh browser context per page: each is a new device to the server.
- `window.confirm` (Reposition, Clear all data, End and debrief with parts left) needs a `page.on('dialog')` handler, or the click hangs.
- Every try is graded and the next starts by itself, so a tool that waits for a part's result reads the "Last try" line, not a done screen.
- `wide.mjs <path>` names the element that makes a page scroll sideways.
- For a before-and-after comparison keep the sim paused and record nothing in between: lesson pages show the closest airport, and Home shows the latest flights. Pages are served from `web/dist`, so don't run `ng build` while a set is being taken. A full set takes about nine minutes.
- A component's rule beats a global rule of the same weight; a parent's rule doesn't reach into a child component; an element created in code, such as the replay canvas, gets no component styles.

## The sim

X-Plane's web API is on `localhost:8086`; `dev/sim-pilot/xp.mjs` has `get`, `set`, and `cmd`.

- **Pause** with `cmd('sim/operation/pause_toggle', 0)`. It is a toggle: read `sim/time/paused` first. A paused sim still streams telemetry.
- **Check the engine before flying.** Prove it on the ground: RPM must rise with throttle. `ENGN_running` reads 1 on REP even when the engine is dead. To start: `ignition_key` 3, `mixture_ratio_all` 1, then `cmd('sim/starters/engage_starter_1', 4)`.
- **Set up doesn't touch the throttle or the trim.** On a runway with power on and nobody steering, the aircraft leaves it: set `throttle_ratio_all` 0 and `parking_brake_ratio` 1. After a set-up on final following a full-power flight, the aircraft balloons: hand the controls to the pilot at once.
- **`dev/sim-pilot`** is a crude autopilot for testing the plumbing. It overrides the controls and does not fly reliably. `fly.mjs <dir> hold` with `<dir>/cmd.json` holding `{"bank":0}` flies straight and level; touch `<dir>/stop` to stop it.
- **When the pilot stops, the yoke and pedals keep the last deflection it wrote.** Pause the sim the moment it is told to stop, write `yoke_pitch_ratio`, `yoke_roll_ratio`, and `yoke_heading_ratio` to 0 while paused, and confirm `override_joystick` is 0. Never let the sim run in the air with nobody on the controls.
- A throttle written once does nothing on REP: write the lever and `ENGN_thro_use` repeatedly, with `override_throttles` on.
- X-Plane's stall warning dataref stays 0 on REP through a full stall; REP has its own (`simcoders/rep/stallwarning/on`).
- A crash bends REP's propeller, and the engine won't start until it is repaired in REP's maintenance menu. `sim/operation/reset_flight` reloads a crashed flight, cold and dark.
- `dev/browser/lessons.mjs <dir> <exerciseId>...` flies exercises through the real page with the pilot. Fly one new kind of lesson at a time and stop on the first crash.

## End to end

1. Build the web app, start the host in the background, check that `/api/live` says `connected: true`.
2. On a temporary school connected to the sim: `node live.mjs straight-level <dir> 125 pilot`, `node live.mjs go-around <dir> 16`, `node live.mjs takeoff <dir> 12`. Read the log for the set-up note, the prompts, the speech requests, and any console error.
3. `node shots.mjs <dir> --all` and read `problems.txt`: only the 404 of the deliberately missing debrief should be there.
4. The tests.
