---
paths:
  - "courses/**"
  - "drafts/**"
---

# Writing lessons and exercises

`courses/positive-rate-ppl/` is C172 PPL: First Solo (seven stages), `courses/positive-rate-ppl-navigation/` is C172 PPL: Visual navigation (ground operations, local navigation, and the solo cross-country), `courses/positive-rate-ifr/` is C172 IFR: Instrument flying (WIP) (flown by the panel alone: basic instrument flying, en route on the GPS and the autopilot, the ILS approach, holds and the VOR approach, then the RNAV approach to LNAV and to LPV minimums), and `courses/positive-rate-ppl-extreme/` is C172 PPL: Extreme conditions (short field, engine failure after takeoff, crosswind landings). `drafts/positive-rate-ppl-advanced/` is unfinished material for later courses: the school does not read it, and it is not groomed.

Each course is a whole package with its own copy of every file. An id means something only within its course. No lesson is in two courses. A mistake refuses the whole course: after a change, restart the school, check that every course is listed, and run `dotnet test PositiveRate.slnx`. The format itself is described in `docs/courses.md`.

## Content

- **This is flight training.** FAA regulations, airspace, and phraseology. Name the source for a limit, and when a course figure differs from the POH give both. Never invent a number.
- **Never copy Navigraph's text, and never tie a lesson to a place.** Everything is in our own words and flyable at any airport.
- **Outside material is a study lesson** (`kind: study` with `source`, `title`, `links`, `lookFor`, `then`), placed just before the first lesson that builds on it. Navigraph is named only there.
- **Written as its author would write it.** "You", never "the student". No "the author", no internal state ("a first estimate", "not tuned"). A figure of the course's own is called that; one from a handbook names it and says to check the POH.
- **Practice first.** A lesson takes from theory only what is needed to fly it.
- **A lesson is one feature**, with parts that can be passed in a row in one recording. Don't build a large lesson to cut the count. When lessons merge, nothing is lost: the removed lesson survives whole as a part.
- **A briefing** is two or three sentences in the instructor's voice on what is flown today and what real situation it practices. No standards, no theory, no menu of options.
- **Margins on power settings only** ("about 1800 RPM"). V-speeds and published figures keep exact targets. Never demand a fixed power setting and a fixed rate together, and don't assume sea level.
- **Exam questions test airmanship**: situations and cause and effect, never the course's grading limits or a bare figure to recite. A stage exam is 20 questions (stage 1 has ten).
- When a stage's lessons change, bring its milestone's `canDo` list and its exam in step.
- Raise an exercise's `syllabusVersion` when a change alters grades.
- **After fixing a fault in one exercise, look for the same fault in all the others.**

## Files

- `course.json`: stages made of sections that list lesson ids. Every stage ends with one `milestone-NN`. A lesson is in a section or in a `practice` skill, never both. No section for a single lesson.
- `lessons/<id>.json`: a flown lesson needs `briefing` and `inBrief` (do, feel, why; read in the debrief).
- `exercises/<id>.json`: how a flown lesson is graded. Some are hand-formatted: edit as text, never load and dump.
- `variables.json`: figures used in many places. `"$vy"` where a number stands; `{vy}`, `{vy:words}`, `{vy:Words}` in text. No arithmetic: a derived figure is its own variable, named by what it means. When unsure whether a 75 is Vy or something else, leave the number and ask.
- A course says it is unfinished with `"unfinished": true` in the manifest, never in its title or summary.
- The Cessna 172 checklists are edited in the checklists app only (`checklists/library/c172s`, with `npm run author` there); `node dev/courses/sync-checklists.mjs` writes them into every course's `checklists.json`, and a test fails when a course differs from the library. Never edit a course's `checklists.json` by hand, except its `title` and `lede`.
- `tests/fixtures/courses/test` is a fixture, not a course: don't polish it or change its lines without the tests that name them.

## Exercises

- **Graded means visible.** Every graded check has a step condition (about 1.5 times the graded limit), an aim on the step, or a whole-task limit (`throughout`) the student can see.
- **Every task is a step sequence**, with each step's own line in `guide`.
- **A part names the state it starts from** as its `entry` (`level`, `slow-clean`, `climb-vy`, `glide`, ...), never level flight followed by a set-up step, unless reaching that state is the lesson. A new common state is one more entry in `entries.json`.
- **A value is graded only once it has settled**: a short `settle` step before a measured hold reached from another speed or rate.
- A whole-task check never shares a task with the transition into the maneuver.
- **A step waits for what the aircraft does, never for a control position.** Wait for the bank, the descent, the horn.
- The ball is graded, never a neutral rudder.
- **Heights around the airport use `heightAboveRunwayFt`**; `heightFtAgl` is for what is about the ground under the aircraft (ground effect, an obstacle, ground reference).
- A bank that can be either way uses `bandAbs`. A heading tolerance uses `turned` 0, since `within` doesn't wrap through north.
- A check scoped by `step` alone reads only a `measure` step. For a stretch over an unmeasured step use `fromStep` and `step` together.
- `"confirm": true` waits for the student's press. Use it on the ground only.
- **Weather**: an exercise is written for a clear, calm, smooth sky; one flown by the instruments asks for `"cloud": true`, which is as calm and smooth. Name `"weather"` only where it needs something else, and `"weather": null` for the weather of the day. A crosswind is written relative to the runway (`windFromRunwayDeg`), never as a true direction.
- **A place of its own** (`startPlace`) only for a lesson that follows a flight flown somewhere in particular, and only as the button beside it: the lesson's texts and checks never name or need the place.
- **Failures** only where asked for. The student must agree before such a lesson records.
- `"unaided"` and `"relaxed"` are for a check ride only. `relaxed` never on load factor, touchdown safety, or the slow side of a speed.
- **A Practice drill** is one movement, a minute or two, ending where it began, scored only by measured checks. Nothing in it waits for a press.

## Prompts

- Short, one thing per line: the action, never a menu of options.
- Anything needed to fly a part is in its prompts, since the short theory is read after the flight.
- A held step that has the student coordinating several things ends with "Eyes outside, with only a glance at the instruments." Not in instrument exercises, ground reference, landings, or stalls.
- In Instrument flying a held step names its scan: "Eyes on the attitude indicator, with a glance at the altimeter." No step there asks for a look outside, a landmark, or a clearing turn.
- A prompt that uses a variable must still read exactly as before when a recorded line exists for it.
- After adding or rewording a prompt, speak it with Piper (`speech.md`).
