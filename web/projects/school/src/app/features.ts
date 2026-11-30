/** The Theory tab, its pages, and every link to them. */
export const SHOW_THEORY = false as boolean;

/** The "Show theory and background" switch on lesson pages and in Profile. */
export const SHOW_LESSON_BACKGROUND = false as boolean;

/** The Skip step button during a recording. A skipped step is "not checked", not failed, so a part can pass with its hard steps skipped: fix that in the grader before switching this on. */
export const SHOW_SKIP_STEP = false as boolean;

/** Developer aid: a listen button beside every step on What is graded, which says whether the line came from a recording or from Piper. */
export const SHOW_LISTEN = true as boolean;

/** The course constructor: "Make a course" and "Duplicate" on the Courses page, and its pages under /authoring. */
export const SHOW_CONSTRUCTOR = true as boolean;
