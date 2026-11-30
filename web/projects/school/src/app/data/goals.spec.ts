import { describe, expect, it } from 'vitest';
import { describeActual, describeGoal, goalSummary, useFields } from './goals';
import { stepsOf } from '../syllabus.service';
import { OUR_COURSES, fieldsFile, syllabusFiles } from '../testing/syllabus-files.spec-helper';

const SPECS = syllabusFiles();
useFields(fieldsFile());

describe('goals', () => {
  it('spells out the established-level targets with their margins', () => {
    const level = stepsOf(SPECS['straight-level'].tasks[0])![0];
    expect(goalSummary(level.conditions)).toBe(
      'Airspeed 90 to 110 kts · Airspeed steady, moving less than ±3 kts · Vertical speed within ±150 ft/min · Bank within ±3° · Pitch steady, moving less than ±1.5°',
    );
  });

  it('names the side of a bank and the direction of a vertical speed', () => {
    expect(describeGoal({ field: 'bankDeg', op: 'near', value: -30, tol: 5 })).toBe('30° left, ±5°');
    expect(describeGoal({ field: 'verticalSpeedFpm', op: '<=', value: -150 })).toBe('descending at least 150 ft/min');
    expect(describeActual({ field: 'bankDeg', op: 'near' }, 28.4)).toBe('28° right');
  });

  it('reads distances on the ground in meters, and two brakes by how far apart they are', () => {
    expect(describeGoal({ field: 'latitudeDeg', op: 'away<=', value: 6 })).toBe('within 6 m of where it began');
    expect(describeGoal({ field: 'latitudeDeg', op: 'away>=', value: 40 })).toBe('at least 40 m from where it began');
    expect(describeActual({ field: 'latitudeDeg', op: 'away<=' }, 4.26)).toBe('4.3 m');
    expect(describeGoal({ field: 'leftBrakeRatio', op: 'apart<=', value: 0.15 })).toBe('even with the other, within 15%');
    expect(describeActual({ field: 'leftBrakeRatio', op: 'apart<=' }, 0.3)).toBe('30% apart');
  });

  it('describes every condition used in the syllabus', () => {
    for (const spec of OUR_COURSES.flatMap((course) => Object.values(syllabusFiles(course)))) {
      for (const task of spec.tasks) {
        for (const step of stepsOf(task) ?? []) {
          for (const c of step.conditions) expect(describeGoal(c)).not.toMatch(/undefined|NaN/);
        }
      }
    }
  });
});
