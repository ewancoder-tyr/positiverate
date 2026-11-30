/** Hours and minutes, as a logbook writes them: 1:05. */
export function hoursMinutes(seconds: number): string {
  const minutes = Math.round(seconds / 60);
  return `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}`;
}

/** Minutes and seconds: 2:07. */
export function minutesSeconds(seconds: number): string {
  const whole = Math.max(0, seconds);
  return `${Math.floor(whole / 60)}:${String(Math.floor(whole % 60)).padStart(2, '0')}`;
}

/** noted: a check passed only within its relaxed limits. */
export function passedLabel(passed: boolean | undefined, noted = false): string {
  return passed ? (noted ? '✓ Passed with notes' : '✓ Passed') : '✗ Not passed';
}

/** Failed checks the student accepted as passed, as a mark beside the verdict. Empty when there are none. */
export function acceptedMark(accepted: number | undefined): string {
  return accepted ? `· ${accepted} accepted` : '';
}

/** Any check passed only within its relaxed limits. */
export function hasNotes(grade: { tasks: { checks: { status: string }[] }[] } | undefined): boolean {
  return !!grade?.tasks.some((t) => t.checks.some((c) => c.status === 'noted'));
}
