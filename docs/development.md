# Development

## Tests

```
dotnet test PositiveRate.slnx
cd web && npm run lint && npx ng test --watch=false
```

The .NET tests replay real recorded flights from `tests/fixtures/recordings` and compare their grades with the pinned ones in `tests/fixtures/grades`. Nothing in `data/` is needed.

## Changing things on purpose

**The grader.** The pinned grades will no longer match. Raise `ExerciseGrader.Version`, run `UPDATE_SNAPSHOTS=1 dotnet test`, and review the diff of `tests/fixtures/grades` to see exactly which grades moved.

**What the API sends.** Change the C# record (`src/PositiveRate.Server/Api/Contracts.cs`; the replay's and charts' records are in `src/PositiveRate.Replay`, a grade's in `src/PositiveRate.Grader/Results`), then regenerate the web app's types:

```
UPDATE_SNAPSHOTS=1 dotnet test tests/PositiveRate.Server.Tests --filter Contracts
```

**The database.** Add a step to the end of `Migrations.cs`. Never edit a step that has been released.

**A telemetry field.** Add the property to `TelemetrySample` and one line to `XPlaneTelemetryMap`. It is then recorded, charted, and usable in exercises. Fields are only ever added: recordings are read back by name, so a field is never renamed or given new units. For the 3D replay to draw it, add it to `ReplaySample` too.

**A kind of check or condition.** Add one class in `src/PositiveRate.Grader/Checks` or `Conditions`, deriving from `CheckSpec` or `ConditionSpec`, with a `[SpecType("name", "what it does")]` attribute. Nothing else needs to list it.

**How a flight is kept on disk.** The file is `PositiveRate.Recording`'s. A new header property or telemetry field needs nothing more. A new layout raises `RecordingHeader.CurrentFormat`, and the reader must still read format 1.

## The web workspace

Everything is run from `web/`:

| Command | What it does |
|---|---|
| `npx ng build` | Builds the school into `web/dist/web/browser`, which the server serves |
| `npx ng serve` | The school's dev server |
| `npm run build:site` | Builds the public website into `web/dist/site/browser` |
| `npm run start:site` | The website's dev server on :4311 |
| `npm run lint` | ESLint and stylelint over every project |
| `npx ng test --watch=false` | The school's tests and the libraries' |

Each page is one component in `web/projects/school/src/app/pages` with its styles and its tests beside it. A test puts a page on the screen with `showPage` (`testing/page.spec-helper.ts`): it gets the real course, a server that answers only what the test says, and a live state the test sets.

Stylesheets are SCSS, in three places under `web/projects/ui/src/styles`:

- `global/_tokens.scss`: colors, fonts, and the page width as CSS custom properties, because the charts, the overlay, and the replay read them while the app runs.
- `tools/`: sizes, breakpoints, and mixins. A component's file starts with `@use 'tools' as *;`.
- `global/`: the rules every page shares, with the website too. Rules only the school has are in `web/projects/school/src/styles/`.

Lint rejects a hex color, a pixel font size or radius, or a hand-written `@media (max-width: ...)` outside those folders, so a new size or color is added to the scale or the tokens first.

## Settings

`src/PositiveRate.Host/appsettings.json` holds the address, the data folder, the course folders, the catalog's address, and what the connector may do to the sim. The school answers only on this computer; for a phone or tablet on the same network to open it, set `Urls` to `http://*:4300`.

`Courses:ExtraDir` names a second course folder anywhere, such as another drive. It is read together with `courses/`.

In a checkout the main course folder is the repository's own `courses/`, so adding or removing a course on the Courses page changes working files. A removed course is moved to `courses/.removed/`, which git ignores.

## Tools in `dev/`

- `dev/browser/`: headless Chromium tools that screenshot every page, drive a lesson through the real buttons, and compare two sets of screenshots. Run `npm install` there once. Tools that record or tick lessons refuse the school on the default port unless told otherwise, so they need a temporary school: `dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:4311 --Storage:DataDir=<tmp> --Connector:Enabled=false`.
- `dev/sim-pilot/`: a crude autopilot for exercising the app in the real sim. It is a test program, not a safe pilot.
- `dev/regression/`: comparing what two builds answer on the same data, for refactors that must change nothing.
- `dev/reports/`: opening a pilot's problem report as a temporary school, with what a report holds and how sent ones are fetched from the website (see its README).
- `dev/voice/`: recording lines and making the Piper pack (see [voices.md](voices.md)).
- `dev/courses/sync-checklists.mjs`: writes the Cessna 172 checklists of the checklists app (`checklists/library/c172s`) into the courses that carry them. Edit them in the app (`npm run author` in `checklists/`), then run it.
- `dev/model/`: converting the replay's aircraft model to glTF.

## Troubleshooting

### The overlay freezes when the browser is on another workspace (Firefox or Zen on Wayland)

The overlay is the in-flight view floated over the sim as a picture-in-picture video. In Firefox and browsers built on it, it stops updating while the browser window sits on a hidden workspace and starts again when you switch back.

The overlay is drawn on a canvas, and Firefox only passes a canvas on to a video when the window gets a screen refresh. A Wayland compositor such as Sway sends none to a window nobody can see.

Open `about:config`, set `widget.wayland.vsync.keep-firing-at-idle` to `true`, and restart the browser. A hidden window is then refreshed `layout.throttled_frame_rate` times a second (1 by default); raise that for a smoother overlay.

### The build fails with analyzer errors that normally don't appear

This happens when the checkout is reached through a symlink: sources resolve to the real path and `.editorconfig` stops matching. Build from the real path (`cd "$(pwd -P)"`).
