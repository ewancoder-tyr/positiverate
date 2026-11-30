// Which school a tool works on when it changes something there: records a flight, ticks a lesson, takes the controls.
// Such a tool never falls back to the school on the default port (4300): a real logbook and real done ticks are not test data.
// It takes BASE=<a temporary school>, and the real school only when that is really meant: BASE=http://localhost:4300 REAL_SCHOOL=1.
// Tools that only look (shots.mjs, charts.mjs, fly.mjs, wide.mjs, overlay.mjs, checklists.mjs) keep their default.
const REAL = /:4300(\/|$)/;

export function schoolToChange(tool) {
  const base = process.env.BASE;
  if (!base) throw new Error(`${tool} changes the school it runs on. Name one: BASE=http://localhost:<port of a temporary school> node ${tool} ... (the real one: BASE=http://localhost:4300 REAL_SCHOOL=1).`);
  if (REAL.test(base) && process.env.REAL_SCHOOL !== '1') throw new Error(`${tool} would record into the real school at ${base}. Add REAL_SCHOOL=1 if that is meant, or name a temporary school.`);
  return base;
}
