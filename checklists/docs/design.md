# How the app behaves, and why

## Running a checklist

- **One list is open at a time.** A whole checklist is too long for a phone; the list being run is what the screen is for. The others are one row each, with their count.
- **Marking a list's last line folds it and opens the next list with something left**, scrolled to the top of the screen. The search goes onward first and then from the top, so a skipped list is come back to. Nothing else moves by itself.
- **A page opens at the first list with something left**, or at the list its address names.
- **The whole line takes the tap**, and marks or unmarks it. A line with a how or why has an `i` at its right end that opens it for that line alone. **Details** in the bar opens every line's, and each list's reason: the same checklist read through for learning.
- **Check all** and **Reset** act on the open list. **Reset all** clears the checklist and takes a second tap within three seconds, because it undoes a whole flight's marks.
- **A group folds** at a tap on its title. Its count is of finished lists.
- **Variants** (G1000, steam gauges) change what lines read and which exist. Marks stay on their lines across a switch.
- **The screen stays on** while a checklist is open (`screen-awake.ts`), where the browser allows it.

## Editing a checklist

- **Edit** in the bar lays the checklist open for writing, in the shape it is run in: its title, summary, rules, and source, then groups of lists of lines. **Done** goes back to running it.
- **One list is open at a time**, as when running. A line is two fields, item and action. Its `⋯` opens the rest: detail, note, what it reads on each variant or whether that variant has it at all, and moving, adding below, deleting.
- **Things move by arrows, not by dragging**: a drag on a phone fights the scroll. A list moved past the edge of its group goes into the neighbouring group.
- **Every change is kept at once** (`edits.ts`), when its field is left. **Undo** in the bar takes back the changes made since the checklist was opened, one at a time, so deleting asks nothing.
- **An edit is the pilot's copy of the whole checklist**, shown in place of the one the app came with, on this device only. The page says "Edited on this device" under it. **Reset to original** drops it, at a second tap.
- **An update never replaces a copy.** When the app's own checklist changed after the copy was begun, the editor says so, and Reset to original shows the new one.
- **A copy that reads as the app's checklist is no copy**: it is dropped at the next start. So an edit that became the default does not come back as an edit when the default changes again.
- **Export** writes the checklist as a file in the library's format (`docs/format.md`); **Import** replaces the open checklist with such a file. That is how an edit gets to another device.
- **Ids.** A group or list of the library keeps its id whatever its title becomes: addresses and marks hang on it. One made in the editor is named after its title, until it is in the library.
- **Marks** are by a line's place in its list, so adding or moving a line shifts the marks after it. Marks last one flight.

### Writing the library

`npm run author` runs the app as `npm start` does, on every network interface, with **Save as default** in the editor. It sends the checklist to `dev/author.mjs`, which writes `library/<aircraft>/<checklist>.json`, formatted as the rest. The app reloads with it as its own checklist, and the copy on the device is gone. It writes only a checklist that `aircraft.json` lists, and refuses one with a problem the editor names (an empty list, a line without an action, an id used twice).

The button and the server exist only there: the build constant `AUTHORING` is false everywhere else, and the deployed app has no code for either. Anyone who can reach the machine's port 4310 while it runs can rewrite the library, so it is for a network you trust.

A new checklist or aircraft, an aircraft's name, and its variants are not edited in the app: they are files and a line of code (`CLAUDE.md`, "Adding to the library").

## A phone first

- One column, at most 720 px wide, on every screen. A tablet shows the same page with more air.
- Touch targets are at least 48 px. Sizes are in `rem`, so the phone's text size setting scales the app.
- `viewport-fit=cover` with `env(safe-area-inset-*)` on the bars: nothing sits under a notch or the home indicator.
- `overscroll-behavior-y: contain`: pulling past the top does not reload an installed app.
- Dark only, in the flight school's colors. The checklist module reads the color and font tokens by name, as it would on another site.
- Switching between an aircraft's checklists replaces the history entry instead of adding one, so Back always leads home.

## Installed and offline

- The manifest (`public/manifest.webmanifest`) makes the app installable: `display: standalone`, icons that are both `maskable` and `any` (drawn full-bleed with the mark inside the middle 80%), and an `apple-touch-icon` for iOS, which ignores the manifest's icons.
- **The service worker** (`ngsw-config.json`) precaches the whole app at the first visit: the scripts, styles, fonts, icons. It is registered once the app is idle, so the first screen is never slowed by it, and not at all under `npm start`.
- **Updates.** A device keeps running the version it started with, so its files always match. A new version is downloaded in the background, looked for at start and whenever the app comes back into view; when it is ready the app shows "A new version is ready" with **Reload**, and otherwise switches at the next start. It never reloads by itself.
- **The server sends `no-cache` for everything without a hash in its name** (`deploy/nginx.conf`): `index.html`, `ngsw.json`, and the worker decide which version a device runs.
- **Installing.** Chrome, Edge, and Samsung Internet let the page offer it: the first page shows "Install on this device". Safari on iPhone and iPad has no dialog, so there the page says where Add to Home Screen is. Neither shows in an installed app (`install-offer.ts`).

## What is stored on the device

| Key                         | Holds                                                                                                                    |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------ |
| `checklists.marks.v1`       | The marked lines (`docs/format.md`, "Marks")                                                                             |
| `checklists.preferences.v1` | The chosen variant of each aircraft, and Details on or off                                                               |
| `checklists.edits.v1`       | The pilot's copies of checklists, by `<aircraft>/<checklist>`, each with a fingerprint of the original it was begun from |

All are `localStorage`, in a browser tab and installed alike: synchronous, and there before the first screen is drawn, so an edited checklist never flashes its original. A copy is some tens of kilobytes, far under the limit. Nothing leaves the device. `Edits` is the only code that stores copies, so syncing them through an account later changes that class alone.

## Known platform issue to watch

Under Samsung's power saving an installed PWA can stop drawing after `history.pushState` until the next touch (found in OverLab on a Galaxy S25, and worked around there by never pushing history on phones). This app pushes only when a checklist is opened from the first page. If the freeze shows here, take OverLab's `ReplaceOnlyLocationStrategy`.
