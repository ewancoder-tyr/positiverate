import { AttemptSummary } from './api.service';
import { MasteryStanding } from './api/contracts';

/**
 * The mastery ladder of a lesson. One pass is all the course asks for. Each level above it tightens every graded limit,
 * and the fifth is flown without help in flight (no cues, no targets in sight) and without seeing the result until the debrief.
 */
export const LEVELS = [
  { title: 'Not passed', factor: 1 },
  { title: 'Passed', factor: 1 },
  { title: 'Steady', factor: 0.9 },
  { title: 'Confident', factor: 0.8 },
  { title: 'Sharp', factor: 0.7 },
  { title: 'Mastery', factor: 0.5 },
];

export const TOP_LEVEL = 5;

/** The top level flown flawlessly: a score of 100, with no lapse outside the targets. */
export const CAPTAIN = 'Captain';

export type { MasteryStanding };

export function masteryOf(attempts: AttemptSummary[]): MasteryStanding {
  const passed = attempts.filter((a) => a.passed);
  return { level: Math.max(0, ...passed.map((a) => a.level ?? 1)), captain: passed.some((a) => a.captain) };
}

/** "Confident", or "Captain" once mastery has been flown flawlessly. */
export function masteryTitle(standing: MasteryStanding): string {
  return standing.captain ? CAPTAIN : LEVELS[standing.level].title;
}

/** How much tighter the limits of a level are, in words: "limits 20% tighter". */
export function tighter(level: number): string {
  const percent = Math.round((1 - LEVELS[level].factor) * 100);
  return percent ? `limits ${percent}% tighter` : 'the limits as written';
}
