import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Shot } from '../components/shot';

/** The words are the site's summary of `courses/positive-rate-ppl/course.json`. */
interface Stage {
  number: number;
  title: string;
  covers: string;
  exam: boolean;
}

interface FlownLesson {
  title: string;
  covers: string;
}

@Component({
  selector: 'app-course-page',
  imports: [RouterLink, Shot],
  templateUrl: './course.page.html',
  styleUrl: './course.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoursePage {
  protected readonly stages: Stage[] = [
    { number: 1, title: 'The controls and the four forces', covers: 'What each control does first and what follows it; lift, weight, thrust, and drag, seen from the cockpit.', exam: true },
    { number: 2, title: 'Basic flying', covers: 'The four fundamentals: straight-and-level, turns, climbs, and descents.', exam: true },
    { number: 3, title: 'Stalls and the dive', covers: 'Both ends of the speed range: the stall, and a dive toward the maximum airspeed with a gentle recovery.', exam: true },
    { number: 4, title: 'Slow flight and flaps', covers: 'Flying accurately close to the stall, flaps up and down; then slips, the steep turn, and stalls under load.', exam: true },
    { number: 5, title: 'Takeoffs and landings', covers: 'The takeoff, the stabilized approach, the flare, and the go-around.', exam: true },
    { number: 6, title: 'The traffic pattern', covers: 'Every leg of the pattern and its numbers, then the whole pattern and the touch-and-go.', exam: true },
    { number: 7, title: 'First solo', covers: 'Three patterns flown alone and judged on every leg: two touch-and-goes and a full stop.', exam: true },
  ];

  /** From `courses/positive-rate-ppl-navigation`. */
  protected readonly navigation: FlownLesson[] = [
    { title: 'Ground operations', covers: 'The fuel, electrical, and ignition systems, the engine start, the taxi by the airport diagram, the run-up, and the shutdown. Then all of it in one flight, from a cold aircraft back to a cold aircraft.' },
    { title: 'Local navigation', covers: 'A route planned on the chart, with checkpoints that can’t be mistaken. Then the route flown by hand, by landmark, heading, and clock, with no moving map.' },
    { title: 'Solo cross-country', covers: 'A flight to another airport, planned and flown alone: a route around high ground, an altitude for every leg, the mixture leaned for the height, the arrival briefed before the airport is in sight, and fuel to have left. Then the exam on the whole course.' },
  ];

  /** From `courses/positive-rate-ifr`. */
  protected readonly instrument: FlownLesson[] = [
    { title: 'Basic instrument flying', covers: 'Level flight, standard-rate turns, climbs, descents, and slow flight inside cloud, by the panel alone.' },
    { title: 'En route by instruments', covers: 'The autopilot flown by its modes, then a whole IFR flight in cloud: a published departure, the route on the GPS, and a landing below the cloud.' },
    { title: 'The ILS approach', covers: 'Down the localizer and the glide slope to minimums: once to a missed approach, once to a landing.' },
    { title: 'The VOR approach', covers: 'A hold entered three ways, then a full procedure approach with a course reversal and a continuous descent you plan yourself.' },
    { title: 'The RNAV approach', covers: 'An RNAV (GPS) approach checked against the chart and flown to LNAV minimums with a continuous descent.' },
    { title: 'The LPV approach', covers: 'The RNAV approach on a glidepath from the satellites: on the autopilot to a missed approach, then by hand to a landing.' },
  ];

  /** From `courses/positive-rate-ppl-extreme`. */
  protected readonly extreme: FlownLesson[] = [
    { title: 'Short-field takeoff and landing', covers: 'Lift off at 51 KIAS and clear 50 ft at 56. Then a 61 KIAS approach to a touchdown on the numbers, graded on the point, the centerline, and the landing roll.' },
    { title: 'Engine failure after takeoff', covers: 'The school stops the engine on the climb-out, once you have agreed to it: low, to land ahead, and above 1,000 ft, to turn back. The debrief shows the height the turn cost.' },
    { title: 'Crosswind landing in turbulence', covers: 'The school sets the wind straight across the runway you are on: 8 knots, then 15, the maximum demonstrated crosswind. Then rough air with no wind, and 15 knots in rough air.' },
  ];
}
