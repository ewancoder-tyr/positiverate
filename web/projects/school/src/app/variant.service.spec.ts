import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ExerciseSpec } from './api/contracts';
import { SyllabusService } from './syllabus.service';
import { VariantService } from './variant.service';

const way = (exerciseId: string, extra: Partial<ExerciseSpec> = {}): ExerciseSpec => ({ exerciseId, ...extra }) as ExerciseSpec;

describe('VariantService', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.resetTestingModule();
    TestBed.inject(SyllabusService).use({
      course: { stages: [], practice: [] },
      lessons: [],
      exercises: [way('tour', { variant: 'Steam gauges' }), way('tour-g1000', { alternativeOf: 'tour', variant: 'G1000' }), way('taxi')],
    });
  });

  it('flies the lesson’s own exercise until another way is chosen, then that way in every lesson that has it', () => {
    const variants = TestBed.inject(VariantService);
    expect(variants.wayFor('tour')?.exerciseId).toBe('tour');

    variants.choose('G1000');

    expect(variants.wayFor('tour')?.exerciseId).toBe('tour-g1000');
    expect(variants.wayFor('taxi')?.exerciseId).toBe('taxi');
  });

  it('finds the lesson of any of its exercises', () => {
    const syllabus = TestBed.inject(SyllabusService);
    expect(syllabus.lessonOf('tour-g1000')).toBe('tour');
    expect(syllabus.waysOf('tour').map((e) => e.exerciseId)).toEqual(['tour', 'tour-g1000']);
    expect(syllabus.waysOf('taxi')).toHaveLength(1);
  });
});
