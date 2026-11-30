import { ExamAnswers, ExamPaper, PaperQuestion } from './exam';

/** One go at a paper. Never changed in place. */
export interface Sitting {
  paper: ExamPaper;
  questions: PaperQuestion[];
  chosen: Record<string, string[]>;
}

/** `random` gives numbers from 0 up to 1, as Math.random does. */
export function shuffled<T>(list: readonly T[], random: () => number): T[] {
  const copy = [...list];
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(random() * (i + 1));
    [copy[i], copy[j]] = [copy[j], copy[i]];
  }
  return copy;
}

/** With `random`, the questions and each question's options come in a new order, so a retake can't be answered by remembering positions. */
export function beginSitting(paper: ExamPaper, random?: () => number): Sitting {
  const questions = random ? shuffled(paper.questions, random).map((q) => ({ ...q, options: shuffled(q.options, random) })) : paper.questions;
  return { paper, questions, chosen: {} };
}

export function choose(sitting: Sitting, question: PaperQuestion, optionId: string): Sitting {
  const now = sitting.chosen[question.id] ?? [];
  const next = !question.multiple ? [optionId] : now.includes(optionId) ? now.filter((id) => id !== optionId) : [...now, optionId];
  return { ...sitting, chosen: { ...sitting.chosen, [question.id]: next } };
}

export function isAnswered(sitting: Sitting, question: PaperQuestion): boolean {
  return (sitting.chosen[question.id]?.length ?? 0) > 0;
}

export function answersOf(sitting: Sitting, seconds?: Record<string, number>): ExamAnswers {
  return { version: sitting.paper.version, chosen: sitting.chosen, ...(seconds && { seconds }) };
}
