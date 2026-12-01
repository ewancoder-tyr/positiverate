# Checklists

Aircraft checklists to run on a phone or tablet: https://checklists.typingrealm.org. An offline-first PWA, installed to the home screen and used in the cockpit. A pilot picks an aircraft and a checklist, marks lines, reads the how and why of any line on request, and can reword any checklist for their own device. Angular 22 (zoneless, signals, standalone), SCSS, `@angular/service-worker`. No backend: the checklists are compiled in, and marks, choices, and the pilot's edits stay in the device's storage.

This folder is a workspace of its own inside the Positive Rate repository and imports nothing from outside itself, so it can move to its own repository (`docs/deployment.md`, "Moving to its own repository"). Until then the repository's rules on commits and deployment apply (`../CLAUDE.md`): work in the working tree, commit only when asked with the `split` skill, never push `main`.

## Commands

All in this folder.

|                             |                                                                                                                                                                          |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Run                         | `npm start`, then http://localhost:4310 (no service worker)                                                                                                              |
| Run it to write the library | `npm run author`: the same on every network interface, so a phone can open it, with **Save as default** in the editor, which writes the edited checklist into `library/` |
| Run the production build    | `npm run build && node dev/serve.mjs`, then http://localhost:4311 (with the service worker: installing, offline)                                                         |
| Check everything            | `npm run check`: lint, format check, tests, build. Leave it clean after every change                                                                                     |
| Format                      | `npm run format`                                                                                                                                                         |
| Look at it                  | `npm run build && npm run shots -- <folder>`: phone and tablet screenshots (the `look` skill)                                                                            |
| Redraw the icons            | `npm run icons`, after changing `public/icons/source/icon.svg` or `public/favicon.svg`                                                                                   |

## Map

| Path                              | What                                                                                                                                                                     |
| --------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `library/<aircraft>/`             | The checklists, as data: `aircraft.json` and one file per checklist (`docs/format.md`)                                                                                   |
| `src/checklist/`                  | The part another site can take: the format's types, the view of a checklist for one variant, the marks, and `ChecklistBoard`. Used through its `index.ts`                |
| `src/app/`                        | The app around it: the library, the two pages, preferences, install offer, screen wake lock, the update notice                                                           |
| `src/app/editing/`                | The editor: the pilot's copies of checklists (`edits.ts`), the editor and its tools, and the save into the library that only `npm run author` has (`save-as-default.ts`) |
| `public/`                         | The manifest, favicon, and icons (drawn by `dev/icons.mjs`, committed)                                                                                                   |
| `deploy/nginx.conf`, `Dockerfile` | The image that serves the app                                                                                                                                            |
| `dev/`                            | Tools with their own `package.json`: `serve.mjs`, `shots.mjs`, `icons.mjs`, `author.mjs`. Not part of the app                                                            |
| `docs/`                           | `format.md` (the checklist format and addresses), `design.md` (how it behaves on a phone, and why), `deployment.md`                                                      |

## Always

- **A checklist is flight material.** Correct terminology, items in the order they are done, the action as the POH words it. Name the source of a checklist in its `source`, and mark a figure that differs from the POH with a `note` that gives both. Never invent a figure. The checklists here are for simulator use and say so.
- **The phone in one hand is the first reader.** Nothing to press is smaller than 48 px, nothing scrolls sideways, sizes are in `rem`, and bars keep clear of the notch (`env(safe-area-inset-*)`). Look at a change on a phone-sized screen before calling it done (`look` skill).
- **It works with no network.** Everything the app shows is in the build and precached by the service worker (`ngsw-config.json`). Nothing is fetched at run time.
- **The app never reloads by itself and never loses a mark.** A new version waits behind the "Reload" notice. Marks and choices are stored at every change. The same holds for an edit. The keys in storage (`checklists.marks.v1`, `checklists.preferences.v1`, `checklists.edits.v1`) and the shape of a mark's key (`<aircraft>/<checklist>/<list>/<item's place>`) are kept, or migrated.
- **Addresses are a contract**: `/<aircraft>/<checklist>` and `/<aircraft>/<checklist>/<list>`, optionally `?variant=<id>`. Other sites link to them (the flight school's lessons will), so an id in `library/` is never renamed without a redirect.
- **The deployed app cannot write the library.** Save as default exists only in the build `npm run author` makes (`AUTHORING` in `angular.json`), beside the server that writes the file. Nothing of it reaches a production build.
- **`src/checklist/` stands alone.** It is given its checklist as inputs and knows no router, no library, and nothing of `src/app`; its stylesheet takes only the color and font tokens. Lint fails on a forbidden import.
- **Text a pilot reads sounds like its maker wrote it.** Short, concrete, no narration of the page, no third person about the author. When unsure, delete.
- **Code comments say why, never what.** No dates, history, or names of people in code.
- **A change is finished when everything that showed the old thing is updated**: the docs here, the tests, `dev/shots.mjs`.
- **Nothing generated goes into git** except the icons: no `dist/`, no `node_modules/`, no screenshots.

## Adding to the library

Rewording a checklist that exists: `npm run author`, Edit, Save as default, then `npm test`. While this folder is in the Positive Rate repository, the flight school's courses carry copies of the Cessna 172 checklists: after any change to `library/c172s/`, run `node ../dev/courses/sync-checklists.mjs`. Something new:

1. A checklist: a file in `library/<aircraft>/`, its id added to that aircraft's `aircraft.json` (the order there is the order offered), and an import in `src/app/library.ts`.
2. An aircraft: a folder with `aircraft.json`, then the same.
3. `npm test`: `library.spec.ts` fails on a file that is not offered, an id that cannot stand in an address or is used twice, an empty line, or a variant the aircraft does not have.

Keep this file short: how something works goes into `docs/`, a procedure into a skill.
