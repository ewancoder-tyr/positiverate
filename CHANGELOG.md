# Changelog

Every release of Positive Rate, newest first.

## Unreleased

## Beta 0.7 (2026-12-02)

- Chris and Charlotte, the two recorded voices, say every line of every course, C172 IFR: Instrument flying (WIP) included.
- A new course, C172 IFR: Instrument flying (WIP). Its first stage, Basic instrument flying, is flown inside cloud: a minute straight and level, standard-rate turns through 180°, a climb and a descent to an altitude with turns in each, and slow flight with the flaps going down and coming up. Each debrief records the pitch attitude you held, and an exam of twenty questions ends the stage.
- C172 IFR: Instrument flying has a second stage, En route by instruments. You fly the autopilot by its modes in cloud: a turn on the heading bug, a descent and a climb of 1,000 ft to the selected altitude with the power set at each level-off, and the aircraft taken back by hand. Then a whole IFR flight from one airport to another 30 NM or more away: a published departure into the cloud, the route on the GPS and the autopilot, and a landing below the cloud. The school grades the autopilot, the GPS course, your cruise altitude, and your height above the ground; you mark the weather, the departure chart, the flight plan, and the minimum altitudes yourself. An exam of twenty questions ends the stage.
- C172 IFR: Instrument flying has a third stage, The ILS approach. You fly the ILS twice in cloud: down the localizer and the glideslope to minimums and a missed approach there, then again to a landing. Both needles are graded within half scale from the intercept to minimums, and the instructor tells you which needle to center when one drifts. An exam of twenty questions ends the stage.
- C172 IFR: Instrument flying has a fourth stage, The VOR approach. First a hold over a VOR, entered three times: direct, parallel, and teardrop, each followed by the hold once around. Then a full procedure VOR approach in cloud with no one to vector you: to the VOR, the course reversal, and a continuous descent from a table you write before the flight, down to minimums. You fly it twice, to a missed approach and to a landing. The school grades the course needle within half scale outbound and inbound, and the descent against a 3° path to the runway. The Reference page has two tables for a 3° descent, by distance and by ground speed, and an exam of twenty questions ends the stage.
- C172 IFR: Instrument flying has a fifth stage, The RNAV approach. You load an RNAV (GPS) approach, check it against the chart, and fly it in cloud to LNAV minimums with a continuous descent: once to a missed approach on the GPS, once to a landing. The school grades the GPS needle within half scale from the initial fix to minimums, and the descent against a 3° path to the runway; you mark the database, the checks against the chart, the approach mode, and the minimums yourself. A new theory page shows how the needle’s full scale narrows toward the runway, the Reference page has a table of it by mode, and an exam of twenty questions ends the stage.
- C172 IFR: Instrument flying has a sixth stage, The LPV approach: the RNAV approach with a glidepath from the satellites. You fly it twice in cloud, first on the autopilot to minimums and a missed approach, then by hand to a landing. The school grades the GPS needle within half scale from the initial fix, the glidepath captured from below, and the glidepath needle within half scale from the capture to minimums; the instructor tells you which needle to center when one drifts. You mark the database, LPV before the final approach fix, and the altitude selector yourself. New theory pages on SBAS and LPV and on the navigation database and its AIRAC cycle, a Reference table of the annunciations on an LPV approach, and an exam of twenty questions end the course’s approaches.
- A stage’s exam can be skipped: Mark as done under the exam completes the stage without it, as on any lesson. The exam stays there to take later.
- The instructor's call for a course needle off center is now “Course. Center the needle.”, on an ILS, a VOR, and the GPS alike.
- C172 PPL: First Solo: Pattern legs grades your airspeed, bank, and ball through the whole crosswind turn, not only its last few degrees.
- Set the weather can put the aircraft inside a smooth, calm layer of solid cloud, for lessons flown by the instruments. The layer begins 2,000 ft below the aircraft, never lower than 1,000 ft above the ground, and ends 5,000 ft above it.
- Checklists: choose G1000 or Steam gauges, and every line reads for your panel, on the page and on the printed sheet. A line the steam panel lacks is no longer listed there. Lines marked before this update are unmarked.
- A course carries its checklists in the format of the checklists app, so a checklist written there goes into a course as it is. A course whose checklists were written for an earlier version is refused until it is updated: update Visual navigation and Extreme conditions from the catalog.
- Every switch, cold and dark: the master switch now goes on before the lights and the avionics, which have no power without it. The dimmers are turned fully down first, and the radio dimmer up once the avionics master is on, so the radio displays can be read.
- C172 PPL: Visual navigation can be flown in a G1000 Cessna 172. The lessons whose switches differ (Every switch, cold and dark; Engine start; the run-up; the shutdown; A complete flight, ramp to ramp) offer Steam gauges or G1000 on the lesson page. The G1000 way tests and arms the standby battery, reads the bus voltages, sets the standby altimeter, checks the HSI against the compass, and switches the standby battery off at the end. Your choice is remembered for every lesson, and a pass in either way passes the lesson.
- C172 PPL: Visual navigation: the after-landing flow now switches the landing light off with the strobes, and the shutdown grades it off while you taxi in. The After landing checklist lists it too.
- Engine start and the run-up wait for your press on the items you check rather than move: every switch off, the fuel selector, the altimeter, the fuel and mixture, the engine instruments, and the ammeter. The run-up now checks the rudder to each side after the ailerons. A complete flight, ramp to ramp, now stops at the hold line and checks the yoke and rudder to each limit before the run-up.
- The run-up checks every item of the Before takeoff checklist: the flight instruments, the fuel quantity, and the warning lights are new. Engine start checks the engine gauges before the start.
- On a G1000, the standby battery must be armed before the engine starts and off once you have shut down, in A complete flight, ramp to ramp, and in the three route flights. On a steam-gauge aircraft these lines do nothing.
- Checklists: the Line up list has the landing light, and the full set lists the G1000's standby battery, its bus voltages, and both avionics switches wherever the quick set does.
- C172 PPL: Visual navigation has three stages: the cross-country and the solo cross-country are one stage, Solo cross-country, ending with one flight of that name. Its study lesson links Navigraph's lessons 13 and 14 together. The flight now also grades the fuel on landing (at least the 30-minute reserve) and asks you to mark your planning and your time in the debrief. The final exam has thirty questions, drawn from both former exams. A pass of the cross-country counts for the new flight.
- C172 PPL: Visual navigation's solo cross-country grades the mixture full rich at touchdown, at airports below 6,000 ft; the overlay shows it as a target for the landing. Where the field is higher, the debrief says the check does not apply.
- C172 PPL: Visual navigation counts you clear of the runway once you are parked 30 m from its centerline, down from 45 m, so a parking spot on a ramp close to the runway completes the lesson.
- Taxi to the runway and Airport signs and markings suggest practice of your own: taxiing the largest, busiest airports in your sim until every sign and marking reads at a glance.
- For course authors: an exercise can be another way to fly a lesson (`alternativeOf`), and each way names its `variant`. The course format is 16.

## Beta 0.6 (2026-11-30)

- A new course, C172 PPL: Visual navigation, follows First Solo. Its first stage is ground operations: every switch found in a cold cockpit, the engine start, the taxi by the airport diagram, the run-up, the shutdown, and a whole flight from your parking spot around the pattern and back to it. The lessons grade what you do with the switches: avionics off through the start, each magneto's drop, the taxi light, the strobes and landing light at the runway, and the order of the shutdown. A written exam ends the stage.
- C172 PPL: Visual navigation has a second stage, local navigation. You plan a route on the chart with checkpoints that can’t be mistaken, fly a box of four timed legs on heading and clock alone, then fly your route from takeoff to landing by landmark, heading, and time. The route lesson checks that you fly by hand with the autopilot off, go at least 8 NM from the airport and come back to land at it, and stay 500 ft or more above the ground on the way. The moving map stays off, and the lesson can be flown again on any route you plan. A written exam ends the stage.
- C172 PPL: Visual navigation has a third stage, the cross-country. You plan a flight to another airport 30 NM or more away: a route around high ground, an altitude for every leg, the point where the descent begins, and the arrival. A new lesson leans the mixture by the tachometer, leans it again after a climb, and enriches it for the descent. Then you fly the plan, from one ramp to another. The school checks that you fly by hand with the autopilot off, the distance, your cruise altitude, 500 ft or more above the ground on the way, and the landing light on for the landing. A written exam ends the stage.
- C172 PPL: Visual navigation ends with a fourth stage, the solo cross-country: a flight to an airport 30 NM or more away that you plan and fly alone, by hand, with nobody calling the steps, a time of your own to keep, and at least 30 minutes of fuel left at the landing. A final exam of twenty questions covers the whole course.
- A lesson can now offer its own airport. Lessons of C172 PPL: Visual navigation that begin on the ramp (Every switch, cold and dark; Engine start; A complete flight, ramp to ramp; the route and cross-country flights) have a button, Start at the lesson’s airport: after you confirm, X-Plane loads a new flight with your aircraft parked at St. Gallen-Altenrhein, engine stopped. Every lesson is still flown at any airport you like, and nothing moves unless you press that button. It needs X-Plane 12.4 or later.
- Report a problem, at the foot of every page: describe what went wrong, choose a recording (the one in progress too, which carries on), and press Send. The report holds your words, the page you are on, that recording with its replay, the course as you have it, the flight connected at that moment, your strictness setting, and the versions of the school, your courses, and your operating system. Your progress, logbook, and name stay out of it, and nothing is sent unless you press Send. Save as a file gives you the same report to keep or send another way.
- The school now answers only on the computer it runs on. To follow a flight on a phone or tablet as before, set `Urls` to `http://*:4300` in `appsettings.json` and start the school again; Profile says the same. There is no login, so open it only on a network you trust.
- Safer handling of files from outside: a voice from the catalog can no longer place a file outside its folder on Windows, the X-Plane folder can no longer be a folder on another computer, a backup with a flight larger than any recording is refused, and a course link that is not a web address is refused however its name is written. Another web site can no longer show the school's pages inside its own.
- For course authors: an exercise can name a `startPlace` (a name, latitude, longitude, and true heading). The course format is 15.

## Beta 0.5 (2026-11-29)

- Chris (American) and Charlotte (British) now say every line of C172 PPL: First Solo and C172 PPL: Extreme conditions, the Practice drills included. Update both courses on the Courses page to hear them.
- For course authors: a task is always a sequence of steps. The `deviation` and `hold` task kinds, which looked for a maneuver from level flight, and an exercise's `level` definition are gone; an exercise that uses them is refused.
- Checklists: the Full checklist no longer lists what only a real aircraft has (the aircraft's documents and inspections, the fire extinguisher and first aid kit, the passenger briefing, recording Hobbs time, locking up). Both checklists now state that they follow the Cessna 172S POH.
- Each device forgets its own choices once after this update (volume, the voice chosen for each course, the replay's options), and "Take control" must be taken again.
- A course's `instructors.json`, other wordings of the instructor's lines, is no longer read. In the list of a course's lines for scripts, the text to say is `text`; `spoken` is gone.
- C172 PPL: Advanced is no longer offered. A course that says it is unfinished is no longer listed anywhere in the school or in the catalog, except one you are trying out from the course constructor.
- A new icon for the school, the website, and the Linux program: the roundel from the certificate's seal, the aircraft in amber inside a ring.
- Crosswind landing in turbulence has a new part before the last: a landing in turbulence with no wind, so you meet the rough air on its own before it comes with 15 knots across. It is graded like the last part, with the wings level at the threshold and at touchdown in place of the wing low into the wind.
- Crosswind landing in turbulence: the rough air of both turbulent parts is half as strong as before.
- Crosswind landing in turbulence: flaps 30 set on final no longer stop the lesson from following your landing; the final now waits for flaps 20 or more. In the landing in turbulence with no wind, the wings may be 8° off level at touchdown, as at the threshold.
- Short-field landing and the three crosswind landings: the final now waits until you are within 30 m of the centerline, the limit it is graded on, instead of 45 m, so the end of the turn onto final no longer counts against you.
- A debrief of a lesson flown in parts opens on the part you did not pass, so what went wrong is the first thing you see. A lesson with every part passed still opens on the first pass.
- A course you complete gives you a certificate: your name, the course, the day you finished, and your mastery, which is the level of your weakest flown lesson. It is shown at the end of the course's last stage, and on a page of its own that prints on white. On the Courses page a completed course carries its seal, the day, and its mastery in place of the progress bar.
- First Solo final exam: the question on what the regulations require before a real first solo is replaced by one on flying alone: what the aircraft does when it is one person lighter.
- The harsh instructor is no longer offered among a course’s voices.
- The exam that ends First Solo is now the First Solo final exam: thirty questions on the whole course, from the effects of the controls to the first solo, asked as situations in the air.
- A failed item you accept in the debrief is now blue instead of green, and the verdict of the recording gains a blue "· 1 accepted" beside it, on the debrief and in Recordings.
- Solo check ride: a small miss on some checks, such as pattern altitude within 150 feet or the downwind a little wide, no longer fails the flight. It is marked in amber, and the ride is passed with notes. Load factor, the touchdown, and flying too slow must still pass outright. Captain still needs every check green.
- Solo check ride: the instructor no longer calls each step of the pattern. You hear "Cleared for takeoff. Fly the pattern, then a touch and go", then "Again" for the second circuit and a full stop on the third, and every leg is graded as before. It ends stopped on the runway with the parking brake set.
- With help hidden, a step that has been waiting for 10 seconds names what it still waits for.
- Help in flight can be shown or hidden while you fly: hidden, the page and the overlay show the instructor's call and the name of each target the step still waits for, with no readings, limits, or hold bar, and the instructor names nothing to correct. Grading is the same. The solo check ride starts with help hidden; level 5 of the mastery ladder is always flown without it.
- Stage 6 exam: the question on how much height the course allows a stall recovery to lose is replaced by one on the secondary stall: what happens when you pull out of a stall before the airspeed has built up.
- Low approach to inspect a runway: the centerline is graded from 300 m before the threshold, along the runway, and in the climb-out, no longer on the final after you are set up, where you are still settling onto it.
- Traffic pattern: the final, from the roll-out to 450 m out, is graded 60 to 77 knots, as in Landing, instead of 74 knots or less, and the call to hold seventy knots waits until you are within 7 knots of it. Short final is graded as before.
- Takeoffs, the traffic pattern, touch-and-go, and the climbs after takeoff in Extreme conditions and Advanced: heights such as 300, 500, 700 ft and pattern altitude are measured above the runway, not above the ground beneath you, so rising terrain past the departure end no longer reads as height lost.
- A turn asked for to the left that goes a little past it, such as the turn to downwind, is no longer read as a turn to the right: 189° left now shows as 189° left and counts.
- Landing, Flare, the crosswind landing, and the short-field landing: "Main wheels first" is judged at the moment of touchdown. A touchdown on the nosewheel, or on all three wheels at once, fails; a touchdown on the main wheels passes, however soon you then lower the nosewheel.
- Landing, Flare, and the traffic pattern: what the flare is (nose up, power smoothly to idle) is said at the threshold, and at the moment itself the instructor says only "Flare."
- Landing and the short-field landing: brakes pressed the moment the nosewheel is down no longer count as early, and the brakes show in percent. The centerline is held within 3 m from the threshold to taxi speed and at touchdown.
- While you fly a lesson that starts on the runway, on final, or in the air, Reposition and fly again puts you back there and carries on with the same recording.
- Takeoffs are flown with flaps 10°, set at the line-up and brought up at 300 ft, in Normal takeoff and climb, the traffic pattern, and the first circuit of the solo check ride. The look back for the extended centerline comes right after liftoff, graded within 50 m. Normal takeoff and climb also grades the ball from liftoff to 300 ft.
- In flight, while you climb toward a height the next call waits for, its targets show your live readings instead of the previous step's targets with no readings.
- Stage 4 exam: the question on climbing slowly at 56 knots now says the flight should be level, so adding power is no longer a fair reading of it.
- Four lessons start straight from the flight they need instead of from cruise first: Accelerated stall awareness from level flight at 85 knots, Forward slip from the glide, Trimmed for a climb from the climb at 75 knots, and the power-on stall from slow flight.
- Steep turn, 45°: the left and the right turn are two parts, each passed on its own. You pick a landmark before rolling in, the instructor takes you round the circle step by step with the bank, altitude, airspeed, ball, and load factor shown as targets all the way, and your rollout on the landmark is graded. A first pass allows 7° of bank, 150 ft, 15 knots, and 15° at the rollout; the higher levels tighten toward the ACS.
- In flight, the targets shown are always those of the step you are flying, even before the instructor has said its line.
- Every step now shows, while you fly it, the targets it is graded on: the airspeed limits through the turn to final and in the go-around, no brakes before the nosewheel is down, the centerline in the rollout, the stall warning staying off after a stall, the rotation speed of a touch-and-go, the level-off 1,000 ft below in the emergency descent, and others that were only seen in the debrief.
- Forward slip: the slip is held for 15 seconds instead of 8, and the instructor asks you to watch the vertical speed increase.
- Banked, but straight is flown differently: hold full right rudder and keep the heading with a left bank, from cruise, with the altitude held and the airspeed watched as it decreases. It is graded on the rudder held full and the heading, with a lenient limit on the altitude, the airspeed lost shown for you to see, no longer on the rate of turn, and is flown to the right only.
- A new lesson in stage 4 of First Solo, Flaps up too soon: in slow flight at 50 KIAS you raise full flaps all at once, feel the aircraft sink into a stall, and recover. It shows why a go-around takes the flaps up in stages.
- V-speeds and markings: every answer now says what the speed stands for and gives its figure, not only its name.
- The stall warning of the Reality Expansion Pack’s Cessna 172 is now heard by the school as soon as its horn sounds; before, a step waiting for the warning could stay where it was while the horn was sounding.
- Stall in the landing configuration: the instructor says at the start that you are practicing the flare gone wrong.
- The instructor’s corrections ("Airspeed. You are slow.") no longer cut off an instruction: a correction waits until the instruction has been said.
- Stall in the landing configuration says what it practices: the flare held too high, flown at a safe altitude.
- Stall in the landing configuration: the altitude lost is now measured from the moment the power is at idle, no longer from the start of the approach descent the lesson asks for.
- How quickly you take the power off in the flare is shown on the debrief without a grade: the landing is judged by its touchdown.
- The touchdown in Normal approach and landing and in the flare lesson is now graded by how fast you were sinking as the wheels touched: 150 ft/min or less, 120 for a touch with power, which is about 1.5 G on the gear. The debrief shows the load factor that sink rate means beside it, and the load factor the sim measured, without a grade.
- The debrief shows tightened limits as they are (1.35 G, not 1.4) and gives a reading the decimals it needs to differ from its limit, so a fail never looks equal to the limit.
- Normal approach and landing: final is graded from 60 to 77 knots, the POH's approach range down to 60, so you can settle on 61 knots as early as you like.
- Retry on a debrief starts at the level the recording was flown at.
- A debrief of a recording flown above level 1 shows the level as a blue badge under the lesson's name, and says when a pass took the recording a level higher.
- Repositioning onto final or base no longer crashes the aircraft where the ground on the approach is higher than where you stand. Before, it could set the engine on fire in the Reality Expansion Pack.
- Airport lighting and PAPI no longer asks about clicking the microphone for the runway lights, which the course doesn't teach.
- The turn to base (Traffic pattern legs) now shows the 85-knot and 1,000 ft/min limits while you clear the turn and settle on base, where they were graded without being shown.
- Turning final: the last call now asks only for a stable final at seventy knots with flaps thirty; "Now land, or go around" comes once you are stable.
- Once a lesson is passed, its page lets you choose any level open to you, from 1 up to the one above your best, and Begin starts at that level. Ending a recording at a higher level unpassed no longer hides the choice: that recording can still be continued, from a smaller button.
- When a lesson is passed and the next level starts by itself, the instructor and the page now say plainly that the lesson is passed and you can move on to the next one. Staying is optional, and a pass at the tighter limits counts for the next level. The overlay and the page mark every level above the first as optional.

## Beta 0.4 (2026-11-23)

- The Courses page lists every course once: yours on top, each saying whether it is from the catalog and up to date, then the courses you can still download.
- A download’s size stands beside its button, and an update is offered on the course’s own card.
- Search courses by name, and sort them by name, by the latest update, or by the newest.
- Making a course, adding one from a file, and the course folders are under Advanced at the foot of the Courses page.
- Back up your progress from Profile as one file, and restore it after reinstalling or on another computer. Profile shows what your progress and your replays take, on disk and in the backup.
- Leave the replays out of a backup to keep it small: every pass, grade, and logbook entry is kept, and those recordings show their grade without a replay.
- A restore first saves what it replaces as a backup of its own.
- A recording whose replay is gone keeps its grade, and Reassess is not offered for it.

## Beta 0.3 (2026-11-23)

- The download is a fraction of its size: the program carries only the parts of .NET it uses, and the instructor’s lines are Opus audio, a third of what they were as mp3.
- Two downloads for each system: the school with C172 PPL: First Solo in it, or the school alone, which is smaller still and downloads its courses itself.
- Every course is in the course catalog on the Courses page, C172 PPL: First Solo among them. A school with no course yet opens on that page with First Solo on top: one press downloads it and opens the school on it.
- Home and Getting started point to the course catalog.
- A course carries its voices itself, each in its own folder.
- The voice is chosen for each course, on its card on the Courses page. Profile keeps the volume and the switch.
- A course comes with one voice, and its other voices are downloaded one by one: listen to a line of each, then download the one you like. C172 PPL: First Solo comes with Chris (American); Charlotte (British) is a download of 4 MB.
- Piper, the synthetic voice, can be chosen for every line.
- The harsh instructor is a voice like any other now, in Chris’s and in Charlotte’s voice, to listen to and download.
- A line you add to a voice can be an mp3 or an Opus file.
- A line a voice has no recording of is taken from the same voice of another course you have, and otherwise said by the synthetic voice, never by another recorded voice.
- “Add voice” works on one voice at a time: pick one of the course’s voices or name a new one, then give its lines your audio.
- A course being made opens as its syllabus: stages, their sections, and their lessons, each added, renamed, moved, and deleted where it stands, and saved as it is changed.
- A new lesson starts as what it is: flown and graded, read and ticked, a pointer to material elsewhere, questions, or a milestone.
- A lesson is edited as blocks: its briefing, where the flight starts, and its tasks, each of steps and checks. A step’s targets are one line each, and what is rarely needed is folded under Advanced.
- Every block opens as its JSON, in an editor that colors the text, keeps the indent, and says where it stops being JSON.
- Presets are chosen from buttons under a task’s steps, and a recording is graded again from the lesson’s page.

## Beta 0.2 (2026-11-23)

The course constructor: courses are made and changed in the school itself.

- Make a course in the school: “Make a course” on the Courses page starts a new one, a copy of one you have (“Duplicate”), or one you have as it is.
- Edit a course’s files in forms or as JSON, with help on a field’s name, Undo and Redo of the last 100 saved changes, and a message at once when the school would refuse the course.
- Add a step to an exercise from a preset, such as “hold 75 knots, within 5, for 20 seconds”: it writes what the instructor says, the target, and the check together. With X-Plane connected, a value can be taken from what the aircraft reads.
- Try a course you are making in the school, grade a flight you have recorded again with its changed limits, and publish it as its next version.

## Beta 0.1 (2026-11-23)

The first public release.

- Three courses for the Cessna 172: C172 PPL: First Solo, seven stages from the first flight to the first solo, each ending with a written exam; C172 PPL: Extreme conditions, with the short-field landing, an engine failure after takeoff, and a crosswind landing; and C172 PPL: Advanced, unfinished.
- Graded lessons flown in parts, with an instructor who calls each step aloud, names a missed target, and says how to correct it.
- A mastery ladder of five levels above the pass, with every try graded.
- Debriefs with charts and a 3D replay of the flight.
- Practice drills beside the course, a logbook, and checklists.
- Courses can be added from a file or from the course catalog, exported, and given a voice of their own.
- Downloads for Windows, macOS (Apple silicon and Intel), and Linux, where the school also comes as an AppImage that keeps your flights and courses in your own folders.
