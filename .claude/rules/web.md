---
paths:
  - "web/**"
---

# The web workspace (Angular)

Six projects in `web/projects`:

| Project | What | May import |
|---|---|---|
| `school` | the school's app; the workspace's root project | everything below except `site` |
| `site` | the public website | `ui` |
| `ui` | what both share: stylesheets, brand, favicon, `PlaneGlyph` | Angular |
| `replay`, `charts` | the 3D replay and the charts, fed entirely by inputs | `ui`, Angular (the replay also three.js) |
| `authoring` | the course constructor's pages | `ui`, Angular |

- The libraries have no build of their own; they are paths in `web/tsconfig.json`. `npm run lint` fails on a forbidden import (`no-restricted-imports` in `eslint.config.mjs`).
- `replay` and `charts` know no API, course, lesson, router, or feature switch. Types they need are declared in them; never import `api/contracts.ts` into a library.
- Don't move a component into `ui` before the site uses it.
- `api/contracts.ts` and `authoring/src/lib/contracts.ts` are generated from the server's types. Never edit them by hand.

Commands, all in `web/`: `npx ng build` (the school), `npm run build:site`, `npm run lint` (all projects), `npx ng test --watch=false`. The school is served from `web/dist`, so a web change needs no server restart.

## Text a user reads

Every label, hint, error, and page reads as written by the person who made it.

- Never the maker in the third person. Impersonal by default, "I" where a subject is needed.
- No narration of the page ("this page shows", "the section below lists"). A sentence that tells the reader what they already see is deleted.
- No internal state ("not flown", "unverified", "an estimate"). A caveat stays only where the student needs it to fly or to trust a grade.
- Short, concrete, a little dry. No lists of three for rhythm, no "not X but Y", no closing summary.
- When in doubt between rewording and deleting, delete.

## The school's app

- The app holds no course content. The course, lessons, exercises, checklists, reference, and page texts come from the server (`syllabus.service.ts`).
- It shows one course at a time. `ApiService.courseId` scopes every call about lessons and exercises; page addresses carry no course id.
- Live state is pushed by the server (`live.service.ts`). The instructor's prompts are decided by the server and only played here. Progress and preferences are kept by the server; only this device's own choices (volume, voice, replay options) stay in browser storage (`settings.service.ts`).
- `RecordingService` is the only way to begin, steer, or end a recording. `RequestState` holds busy and error for a component's requests.
- **A line is played through `LineSounds.open`, never `new Audio(url)`**: the school may answer Opus, which the page decodes itself. A line with no audio is said by `BrowserSpeech`. A new place that plays a line does both, and always asks with a course (`ApiService.speechUrl`).
- Every course is the same on the Courses page: none is marked as the school's own, and each has Export and Remove. The catalog's state comes from the school (`CatalogService`), never from the catalog itself, and a catalog that can't be read is one quiet line, never red.
- Standalone modules (`checklists/`, `exams/`) import nothing from the rest of the app, keep their own stylesheet, and are used through their `index.ts`.
- Feature switches are in `features.ts`. A switched-off feature keeps its code and tests.
- The dev tools in `dev/browser/` find buttons by their labels and the class `recorder`: renaming one means updating the tools.

## What goes where on a page

- **A flown lesson's page shows only what is needed at that moment.** Before a recording: the short briefing, what must be so before Begin, and the chosen part's caution. During one: the overlay and buttons. Everything else goes on the debrief, an optional tab, or a prompt.
- Nothing may look graded before a recording starts, and anything graded is visible as a target.
- One width for every page (`--page-width`).
- A page below another uses `app-crumbs`; a part that waits for the server uses `loading-flight`.
- A chart covering the same stretch as its neighbors is given their `ChartLink`.
- `PlaneGlyph` marks only the way forward (Begin, Continue, Open the lesson). Small links keep the plain arrow.

## Components

- A page composes components and holds only what is its own. A piece with its own markup, styles, and logic is a component in `components/`, or a service when the state is shared.
- A component whose host only groups content uses `:host { display: contents; }`.
- A test shows a page with `showPage` (`testing/page.spec-helper.ts`): the real course, a server that answers only what the test says, and a live state the test sets.

## Stylesheets (SCSS)

- **Tokens** (`ui/src/styles/global/_tokens.scss`): colors, fonts, `--page-width` as CSS custom properties. Never turn them into `$variables`: the charts, the overlay, and the replay read them at run time.
- **Tools** (`ui/src/styles/tools/`): sizes (`_scale.scss`), breakpoints, and mixins. Nothing here writes a rule.
- **Global rules** (`ui/src/styles/global/`) are shared with the website; the school's own are in `school/src/styles/`. `school/src/styles.scss` assembles both, and its order decides which rule wins.
- Every component has a `.scss` beside it, starting with `@use 'tools' as *;`. No inline `styles`. A responsive change is nested in the rule it changes (`@include below(phone)`).
- `.primary` and `.ghost` are a button's look only. Width and margin are the caller's (`button-block`, `button-large`).
- Before writing a size or a color, take one from `_scale.scss` or the tokens. Lint rejects hex colors, pixel font sizes and radii, and hand-written width media queries outside those files.
