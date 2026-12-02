export interface SitePage {
  /** Without slashes: '' is the front page. */
  path: string;
  /** In the header and the footer. */
  label: string;
  /** The tab's title; the school's name is added. */
  title: string;
  /** One sentence for search engines and link previews. */
  description: string;
}

/**
 * In the header's order. The routes (app.routes.ts) and the static pages the build writes (app.routes.server.ts)
 * are made from this list; public/sitemap.xml is written by hand and must name the same addresses.
 */
export const PAGES: SitePage[] = [
  {
    path: '',
    label: 'Home',
    title: 'A flight school for X-Plane 12',
    description:
      'Positive Rate is a free flight school for X-Plane 12: a private pilot course in a Cessna 172 up to the first solo, briefed, flown, graded, and debriefed on your own computer.',
  },
  {
    path: 'features',
    label: 'Features',
    title: 'Features',
    description:
      'Graded lessons flown in parts, an instructor’s voice, a mastery ladder, debriefs with charts and a 3D replay, exams, checklists, and a logbook.',
  },
  {
    path: 'course',
    label: 'The course',
    title: 'C172 PPL: First Solo',
    description:
      'C172 PPL: First Solo: seven stages in a steam-gauge Cessna 172, from the first look at the controls to the first solo. Then C172 PPL: Visual navigation, as far as a solo cross-country, C172 IFR: Instrument flying (WIP), from the scan to the LPV approach, and C172 PPL: Extreme conditions: a short field, an engine failure after takeoff, and crosswind landings.',
  },
  {
    path: 'docs',
    label: 'Documentation',
    title: 'Documentation',
    description:
      'How to start the school, connect X-Plane, fly a first lesson, read a debrief, follow a flight on other devices, and where your data lives.',
  },
  {
    path: 'limits',
    label: 'Limits and credits',
    title: 'Limits and credits',
    description:
      'What Positive Rate cannot do, what it sends over the internet, and the licences and credits of what it is built with.',
  },
  {
    path: 'download',
    label: 'Download',
    title: 'Download',
    description: 'Download Positive Rate for Windows, macOS, or Linux, free, and read what changed in each release.',
  },
  {
    path: 'creators',
    label: 'For creators',
    title: 'For creators',
    description:
      'Make a course for Positive Rate in the school itself: start one or copy one, lay out its syllabus, edit its lessons, add steps from presets, fly it, grade a flight again, publish it, and share it as a file.',
  },
];

/** For an address the site does not have. The host answers it with status 404. */
export const NOT_FOUND = 'not-found';
