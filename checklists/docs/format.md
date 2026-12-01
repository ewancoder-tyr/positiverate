# The checklist format

The library is the folder `library/`: one folder per aircraft, named by the aircraft's id.

```
library/
  c172s/
    aircraft.json
    quick.json
    full.json
    procedures.json
```

The types are in `src/checklist/model.ts` (a checklist) and `src/app/library.ts` (an aircraft).

## An aircraft: `aircraft.json`

```json
{
  "id": "c172s",
  "name": "Cessna 172S Skyhawk",
  "variants": [
    { "id": "g1000", "label": "G1000" },
    { "id": "steam", "label": "Steam gauges" }
  ],
  "checklists": ["quick", "full", "procedures"]
}
```

- `checklists` lists the checklist files by id, in the order they are offered.
- `variants` are the fits of the aircraft whose checklist lines differ: a panel, an engine, floats. Optional. The first is shown until the pilot chooses another; the choice is remembered per aircraft.

## A checklist: `<id>.json`

A checklist is groups (a phase of the flight) of lists (what is run in one go) of items (one line).

```json
{
  "id": "quick",
  "title": "Quick",
  "summary": "Short reference for use in flight.",
  "source": "The normal procedures of the Cessna 172S POH (Section 4), shortened for use in flight.",
  "rules": ["Call out every item, even when alone."],
  "groups": [
    {
      "id": "on-ground",
      "title": "On ground",
      "lists": [
        {
          "id": "before-engine-start",
          "title": "Before engine start",
          "when": "Only when the engine is cold",
          "why": "Prepares the engine and warns anyone nearby.",
          "items": [
            { "item": "Throttle", "action": "OPEN ¼ INCH" },
            { "item": "Standby battery", "action": "ARM", "variants": { "steam": null } },
            {
              "item": "Avionics switches (BUS 1 & 2)",
              "action": "OFF",
              "variants": { "steam": { "item": "Avionics master" } }
            },
            {
              "item": "Throttle",
              "action": "1800 RPM",
              "detail": "Hold the brakes and watch outside for movement.",
              "note": "C172S POH: 1800 RPM. Some schools use 1700."
            }
          ]
        }
      ]
    }
  ]
}
```

| Field                 | Meaning                                                                                                                                 |
| --------------------- | --------------------------------------------------------------------------------------------------------------------------------------- |
| `summary`             | One line under the checklist's title on the first page                                                                                  |
| `source`              | Where the checklist comes from and what it is good for, shown under it                                                                  |
| `rules`               | How to run it, shown above it. Optional                                                                                                 |
| list `when`           | The condition for running the list. Always shown                                                                                        |
| list `why`            | What the list is for. Shown with Details on                                                                                             |
| item `item`, `action` | What to check, and what it should read or be set to                                                                                     |
| item `detail`         | How or why. Shown when the pilot asks for that line, or with Details on                                                                 |
| item `note`           | A labelled difference from the POH or another source, shown with the detail                                                             |
| item `variants`       | By variant id: `{ "item"?, "action"? }` where the line reads differently on that variant, or `null` where that variant has no such line |

Different levels of detail are different checklists of the same aircraft (Quick, Full), not a switch inside one.

## Ids

Lower-case letters, digits, and single hyphens. An aircraft's id is unique in the library, a checklist's within its aircraft, a group's and a list's within their checklist. `library.spec.ts` checks all of it.

Ids are kept when a title changes: they are part of addresses that other sites link to, and of the keys the marks are stored under.

## Addresses

| Address                          | Opens                                                             |
| -------------------------------- | ----------------------------------------------------------------- |
| `/`                              | Every aircraft and its checklists                                 |
| `/<aircraft>/<checklist>`        | The checklist, at its first list with something left              |
| `/<aircraft>/<checklist>/<list>` | The checklist with that list open                                 |
| `...?variant=<id>`               | The same, with that variant chosen, as if the pilot had chosen it |

An address that names nothing in the library says so and links home.

## Marks

A mark is stored under `<aircraft>/<checklist>/<list>/<n>`, where `n` is the item's place among all the list's items, whatever the variant. So a mark stays on its line when the variant is switched, and a line a variant lacks is neither shown nor counted. Inserting an item in the middle of a list moves the marks after it by one; marks last one flight, so that is accepted.
