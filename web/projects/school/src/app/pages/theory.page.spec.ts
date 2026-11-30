import { describe, expect, it } from 'vitest';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { TheoryListPage, TheoryTopicPage } from './theory.page';

const syllabus = realSyllabus();
const main = syllabus.lessons;
const THEORY = syllabus.theory!;

describe('TheoryListPage', () => {
  it('lists every topic, the core ones first, with how many lessons use each', async () => {
    const page = await showPage(TheoryListPage, { syllabus });
    expect(page.texts('.link-card b')).toEqual([...THEORY.filter((t) => !t.additional), ...THEORY.filter((t) => t.additional)].map((t) => t.title));
    const first = THEORY.find((t) => !t.additional)!;
    const count = main.filter((l) => l.theory.includes(first.id)).length;
    expect(page.texts('.link-card')[0]).toContain(`${count} ${count === 1 ? 'lesson' : 'lessons'}`);
  });
});

describe('TheoryTopicPage', () => {
  it('shows every topic with its points', async () => {
    for (const topic of THEORY) {
      const page = await showPage(TheoryTopicPage, { syllabus, inputs: { id: topic.id } });
      expect(page.texts('h1'), topic.id).toEqual([topic.title]);
      expect(page.element.querySelectorAll('.theory > li').length, topic.id).toBeGreaterThan(0);
    }
  });

  it('shows the figure of a topic that has one, with its key', async () => {
    const topic = THEORY.find((t) => t.figure?.key)!;
    const page = await showPage(TheoryTopicPage, { syllabus, inputs: { id: topic.id } });
    expect(page.element.querySelector('.theory-figure img')?.getAttribute('src')).toBe(`/api/courses/${syllabus.manifest!.id}/images/${topic.figure!.src}`);
    expect(page.texts('.figure-key li')).toEqual(topic.figure!.key!.map((k) => k.label));
  });

  it('links the lessons that use the topic, and shows which are done', async () => {
    const topic = THEORY[0];
    const related = main.filter((l) => l.theory.includes(topic.id));
    const page = await showPage(TheoryTopicPage, { syllabus, inputs: { id: topic.id }, done: [related[0].id] });
    const links = [...page.element.querySelectorAll('.board:first-child .practice li')];
    expect(links).toHaveLength(related.length);
    expect(links[0].classList.contains('done')).toBe(true);
    expect(links[0].querySelector('a')?.getAttribute('href')).toBe(`/exercises/${related[0].id}`);
  });

  it('says so when the topic does not exist', async () => {
    const page = await showPage(TheoryTopicPage, { syllabus, inputs: { id: 'nope' } });
    expect(page.text()).toContain('Unable: no such topic.');
  });
});
