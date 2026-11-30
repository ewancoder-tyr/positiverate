---
paths:
  - "web/projects/site/**"
  - "site/**"
  - "compose.yml"
  - "src/PositiveRate.Site/**"
  - "dev/browser/site*.mjs"
---

# The public website

Everything in `web.md` under "Text a user reads" holds here, strictly: the site is written in the first person by its maker.

- Every page is listed in `src/app/pages.ts`; the header, the routes, and the prerender are made from that list. A new page also goes into `app.routes.ts`, `public/sitemap.xml`, and `dev/browser/site.mjs`.
- `src/app/site.ts` holds the address, the tagline, and `INDEXABLE`, the one switch for `noindex`.
- **It states only what the school really does.** Nothing planned, nothing unverified.
- **Pilot pages advertise what a pilot experiences.** Everything about making or changing a course lives on For creators (`/creators`) and nowhere else; a pilot page carries at most one short pointer to it.
- No text names a place to fly to, or a competitor. "Any airport" is said with its limit (runways on land).
- Every picture is a real page of the school, retaken with `dev/browser/site-pictures.mjs` (and `constructor-pictures.mjs`) when that page changes its look.
- `src/PositiveRate.Site` serves the prerendered site, the catalog folder under `/catalog/`, and `GET /api/health`, and takes problem reports at `POST /api/reports`. It references nothing of the school.
- **The reports inbox only takes** (`ReportInbox`): it writes under a name it makes, and never lists, opens, unpacks, or serves a report. It has no account in front of it, so every way in is limited (a report, an address an hour, the whole folder), and a new one must be too.

## Limits and credits must keep saying

- Aerial photographs in the replay cover the United States only; elsewhere the same choice shows the street map.
- The replay's map needs an internet connection. The terrain does not, once a place has been flown.
- What goes over the internet: the catalog request from the school, the map and elevation tiles from the browser, and a problem report when the student presses Send. No account, and nothing about the student otherwise.
- The school has no login: it answers only on its own computer until it is opened to the local network, and then every device there.
- Courses made by others are not checked.
- What the recorded voices cover, and that a line nobody voiced is said by the browser.
- What has not been tested (Windows, macOS, other aircraft, Safari).
- Credits: OpenStreetMap contributors, USDA and USGS The National Map, Tilezen and its sources, the FlightGear c172p team (GPL), Piper and its voice's dataset (CC BY-NC-SA), ElevenLabs, and the libraries and fonts.

When a feature ships with a limit or someone else's work, it gets its line there in the same change.

## Deploying

Every push to `main` deploys the site; nothing is deployed from a working tree, and never push to `main` yourself. `web/projects/site/src/app/release.ts` is empty in a checkout: the pipeline fills it from the published release, and the filled file is never committed. Details: `docs/releasing.md`.
