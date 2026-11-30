/** An exam as the candidate may see it: nothing in it tells which option is correct. */
export interface ExamPaper {
  id: string;
  title: string;
  /** Sent back with the answers, so answers to an exam that has since changed are not graded against the new one. */
  version: number;
  /** The share of the questions that must be answered correctly, from 1 to 100. */
  passPercent: number;
  questions: PaperQuestion[];
  /** What the candidate reads before the first question. */
  intro?: string;
}

export interface PaperQuestion {
  id: string;
  text: string;
  /** Choose every option that applies. Otherwise choose one. */
  multiple: boolean;
  options: PaperOption[];
  topic?: string;
}

export interface PaperOption {
  id: string;
  text: string;
}

/** The ids of the options chosen, by question id. */
export interface ExamAnswers {
  version: number;
  chosen: Record<string, string[]>;
  /** How long each question was on show, by question id. Recorded with the result, never judged. */
  seconds?: Record<string, number>;
}

/** Carries every question and option as text, so it reads without the paper. */
export interface ExamResult {
  examId: string;
  version: number;
  correct: number;
  total: number;
  percent: number;
  passPercent: number;
  passed: boolean;
  questions: QuestionResult[];
  topics: TopicResult[];
  /** Time spent on all the questions together. Absent when no time was kept. */
  seconds?: number;
}

export interface QuestionResult {
  id: string;
  text: string;
  multiple: boolean;
  answered: boolean;
  correct: boolean;
  options: OptionResult[];
  topic?: string;
  /** The explanation, shown whether the answer was right or wrong. */
  why?: string;
  /** Absent when no time was kept. */
  seconds?: number;
}

export interface SittingEntry {
  id: string;
  takenAt: string;
  correct: number;
  total: number;
  percent: number;
  passed: boolean;
  seconds?: number;
}

export interface OptionResult {
  id: string;
  text: string;
  correct: boolean;
  chosen: boolean;
}

export interface TopicResult {
  topic: string;
  correct: number;
  total: number;
}

/** How many of `total` questions must be right to pass. */
export function neededOf(total: number, passPercent: number): number {
  return Math.ceil((passPercent * total) / 100);
}

export function neededToPass(paper: Pick<ExamPaper, 'passPercent' | 'questions'>): number {
  return neededOf(paper.questions.length, paper.passPercent);
}

/** Minutes and seconds, such as 2:07. */
export function clock(seconds: number): string {
  const whole = Math.round(seconds);
  return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`;
}

/** Two digits: 03. */
export function callNumber(n: number): string {
  return String(n).padStart(2, '0');
}
