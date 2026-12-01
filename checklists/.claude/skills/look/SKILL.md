---
name: look
description: How to look at the checklists app after a change - phone and tablet screenshots of the production build with lines marked, the service worker and installing, and what to check on them. Use before calling a visible change done, and when asked for a screenshot of the checklists app.
---

# Looking at the checklists app

All commands run in the `checklists/` folder (the root, once this is its own repository).

## Screenshots

```
npm run build
npm run shots -- <folder>
```

`dev/shots.mjs` serves the build itself, opens it in headless Chromium at a phone's size (390 by 844) and a tablet's (820 by 1180), taps through it as a thumb would, and writes one picture per state into the folder: the Quick checklist untouched, with lines marked, and after a list was finished; the Full checklist opened at one list with the steam variant, with one line's how and why, with Details on, and in the editor with a list and one of its lines open; the first page with a count.

- Once: `npm install` in `dev/`. Chromium is `/usr/bin/chromium` unless `CHROMIUM` names another.
- Write the pictures to a scratch folder, never into the repository.
- The last line per device must read `scrolls sideways: nowhere | console errors: none`. Anything else is a defect.
- **Read the pictures.** On each, check: nothing is cut off or overlaps; every line's item and action are both readable in full; the open list's top is under the bar, not behind it; the tally does not cover the line being marked; in the editor, every field shows its whole text.
- A new state worth looking at (a new control, a new kind of line) gets a step in `dev/shots.mjs`. A renamed class there breaks the tool: update it with the change.

## The installed app, by hand

`npm start` has no service worker. For anything about installing, offline use, or updates:

```
npm run build && node dev/serve.mjs
```

Then http://localhost:4311 in Chromium: DevTools, Application shows the manifest and the service worker. To see an update arrive, change something, build again, and bring the tab back into view: "A new version is ready" must appear, and nothing may reload before Reload is pressed.

To try it on a real phone, the build must be served over HTTPS (a service worker runs nowhere else, except on localhost): use the deployed site.

## What to run besides

`npm run check` after every change: lint, format check, tests, build.
