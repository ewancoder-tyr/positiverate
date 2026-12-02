# Writing a course

A course is one folder with everything it needs inside. `courses/positive-rate-ppl/` is the best example; `courses/positive-rate-ppl-extreme/` is a small one.

The school reads every course folder when it starts and again when one is added or removed. It checks every file. A mistake refuses the whole course with a message that names the file: it is logged, shown on the Courses page, and the school runs without that course.

The course constructor in the app ("Make a course" on the Courses page) writes the same files through forms. This page describes them directly.

## Files

| File | What it holds |
|---|---|
| `manifest.json` | `id` (the folder's name), `format`, `version`, `title`, `summary`, `author`, `aircraft`, `licence`; optionally `order` (its place among its author's courses), `defaultVoice`, `lowFuelKg`, `unfinished` |
| `course.json` | Stages, made of sections that list lesson ids; `practice` for drills beside the course; the welcome texts, links, and required hours |
| `lessons/<id>.json` | What the student reads |
| `exercises/<id>.json` | How a flown lesson is graded |
| `exams/<id>.json` | The exam that ends a stage |
| `entries.json` | Shared starting states (level flight, a climb, slow flight) |
| `variables.json` | Figures used in many places |
| `checklists.json`, `reference.json`, `theory.json`, `images/` | The course's own pages and pictures |
| `voice/<name>/`, `voice-fallback/` | Its voices and fallback audio ([voices.md](voices.md)) |

## Lessons

Add `lessons/<id>.json`, and `exercises/<id>.json` if it is flown, and name the lesson in a section of `course.json`. Every lesson belongs to one section, and its number comes from its place there.

A flown lesson needs a short `briefing` for the start screen and `inBrief` (`do`, `feel`, `why`), which is read in the debrief.

## Exercises

An exercise is made of **tasks**. A task is **steps**, each called by the instructor with targets and a hold, and **checks**, which are what is graded. After changing an exercise in a way that alters grades, raise its `syllabusVersion`.

**Start from a known state.** Give a part `"entry": "level"` and the school puts the shared opening task from `entries.json` in front of it. It must be held for ten seconds, is not scored, and is followed by a five-second pause before the first call. Other entries (`slow-clean`, `climb-vy`, `glide`, ...) work the same way. Don't write a level step of your own.

**Fly it in parts.** List `parts`, each with an `id`, a `title`, the ids of its `tasks`, and optionally its own `entry` and `brief`. The student flies one part, hears its score, and the next try starts by itself: the same part after a fail, the next after a pass. A lesson is passed when every part is passed in one recording. `exercises/controls.json` is an example.

**Practice drills.** Put a lesson's id in a skill under `practice` in `course.json` in place of a section. Its parts are the drills, so give every part measured checks.

**Variables.** Declare a figure in `variables.json` (id, value, label, unit, source). Write `"$id"` where a number stands and `{id}`, `{id:words}`, or `{id:Words}` inside a text. There is no arithmetic: a derived figure is its own variable.

### Weather

Every exercise can have its weather set by the student with a button: by default a clear sky, calm and smooth. For anything else add

```json
"weather": { "windKt": 12, "windFromDeg": 270, "turbulence": 0.05 }
```

Turbulence runs 0 to 1 and is steep: 0.05 is already moderate. `"cloud": true` puts the aircraft inside one solid layer of cloud, for an exercise flown by the instruments: it begins 2,000 ft below the aircraft, never lower than 1,000 ft above the ground, and ends 5,000 ft above it. `"weather": null` means the weather of the day. Placing the aircraft never changes the weather.

For a crosswind at any airport, write the wind relative to the runway: `"weather": { "windKt": 15, "windFromRunwayDeg": 270 }` is 15 knots straight across from the left. For grading, the telemetry has `runwayHeadingOffDeg`, `runwayDriftKt`, `crosswindKt`, and, measured toward the wind, `bankIntoWindDeg`, `rollIntoWindRatio`, and `downwindGearOnGround`. `positive-rate-ppl-extreme/exercises/crosswind-landing.json` is an example.

A part may carry `setUp` and `weather` of its own: a takeoff from the runway and a landing from final in one lesson, or the same landing in three winds.

### Failures

```json
"failures": [{ "systems": ["engine"], "step": "<step id>", "afterSeconds": 5, "upToSeconds": 30 }]
```

Of several systems one is picked at random, at a moment between the two times after the step is called. The student must agree on the lesson page before such a lesson records, and the school repairs what it failed when the recording ends.

### A place of its own

```json
"startPlace": { "name": "Somewhere Field (XXXX), on the east apron", "latitudeDeg": 47.4871, "longitudeDeg": 9.5624, "headingDegTrue": 277 }
```

Every exercise is flown wherever the student is. One that follows a flight flown somewhere in particular can also name that spot: the lesson page then offers a button that, once the student confirms, has X-Plane load a new flight there in the student's own aircraft, on the ground with the engine stopped. Nothing begins by itself, and the weather and the time stay as they are. It needs X-Plane 12.4 or later and a spot within 3 NM of an airport X-Plane has. Keep the lesson's texts free of the place, so it reads the same anywhere.

### Another way to fly a lesson

```json
"alternativeOf": "engine-start", "variant": "G1000"
```

A lesson can be flown in more than one way, such as on a steam-gauge panel and on a G1000. Its own exercise keeps the lesson's id; each other way is an exercise of its own id that names the lesson in `alternativeOf`. Every exercise of such a lesson names its `variant`, and the lesson page offers them as a choice, remembered for every lesson. A pass of any of them passes the lesson. Keep the lesson's texts true for every way, and put what differs into each exercise's prompts and part briefs.

## Exams

`exams/<id>.json` holds `id`, `title`, `version`, `passPercent`, an optional `intro`, and `questions`: each with an `id`, a `text`, an optional `topic` and `why`, and `options` with `"correct": true` on the right ones. More than one correct option makes it a question where every one that applies is chosen. Name the exam in the stage's milestone lesson with `"exam": "<id>"`; the milestone is then done by passing the exam, or marked done by hand like any lesson. Raise `version` when a change alters what a set of answers scores.

## Checklists

`checklists.json` holds the page's `title` and `lede`, the aircraft's `variants`, and `checklists`:

```json
{
  "title": "Checklists",
  "lede": "Cessna 172, from pre-start to securing the airplane.",
  "variants": [{ "id": "g1000", "label": "G1000" }, { "id": "steam", "label": "Steam gauges" }],
  "checklists": [
    {
      "id": "quick",
      "title": "Quick",
      "summary": "Short reference for use in flight.",
      "groups": [
        {
          "id": "on-ground",
          "title": "On ground",
          "lists": [
            {
              "id": "cockpit-setup",
              "title": "Cockpit setup",
              "items": [
                { "item": "Brakes", "action": "SET" },
                { "item": "Standby battery", "action": "ARM", "variants": { "steam": null } },
                { "item": "Avionics switches (BUS 1 & 2)", "action": "OFF", "variants": { "steam": { "item": "Avionics master" } } }
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

Each entry of `checklists` is a checklist in the format of the checklists app ([checklists/docs/format.md](../checklists/docs/format.md) describes every property). A checklist written or reworded in that app is taken as it is: Export there, then put the file's content into `checklists`. The Checklists page offers the checklists by `title` and the `variants` by `label`; a line reads as its `variants` entry for the chosen one says, and is left out where that entry is `null`. A variant named on a line must be in `variants`. Ids are lower-case letters, digits, and single dashes; they key the student's marks, so keep one when its title changes.

The Cessna 172 checklists of our own courses are written in the checklists app's library and copied in by `node dev/courses/sync-checklists.mjs`.

## Sharing

The Courses page exports any course as `<id>-<version>.zip` and adds one from such a file. A zip of the folder made by any tool on any system is taken, and so is a folder copied into `courses/` by hand.

## The format number

`format` in the manifest says which school can read the course. A school refuses a course written in a later format than it knows. When the school learns to read something new (a file, a property, a kind of check), `CourseFormat.Current` is raised, and a course that uses it states that format. `startPlace` needs format 15, `alternativeOf` and `variant` format 16, `checklists.json` format 17, `cloud` in a weather format 18.
