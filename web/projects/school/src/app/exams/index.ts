// Imports nothing from the rest of the app (only Angular and the global style tokens) and sends no requests: the host gives it
// a paper, takes the answers, has them graded, and gives back the result. So it can move to another app.
export * from './exam';
export * from './exam-sitting';
export { ExamRunner } from './exam-runner';
export { ExamReview } from './exam-review';
export { ExamGauge } from './exam-gauge';
export { ExamLog } from './exam-log';
