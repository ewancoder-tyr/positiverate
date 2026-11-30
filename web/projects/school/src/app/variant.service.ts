import { Injectable, inject, signal } from '@angular/core';
import { ExerciseSpec } from './api/contracts';
import { SettingsService } from './settings.service';
import { SyllabusService } from './syllabus.service';

const KEY = 'variant';

/**
 * Which way to fly a lesson that offers several, such as a steam-gauge panel or a G1000. One choice for every lesson,
 * since it follows the aircraft the student flies: choosing "G1000" in one lesson picks it in the next.
 */
@Injectable({ providedIn: 'root' })
export class VariantService {
  private readonly settings = inject(SettingsService);
  private readonly syllabus = inject(SyllabusService);

  /** The variant last chosen. Null until the student chooses one. */
  readonly chosen = signal<string | null>(this.settings.text(KEY));

  choose(variant: string): void {
    this.settings.save(KEY, variant);
    this.chosen.set(variant);
  }

  /** The exercise to fly for the lesson: the chosen variant where the lesson has it, otherwise the lesson's own. Undefined for a lesson that isn't flown. */
  wayFor(lessonId: string): ExerciseSpec | undefined {
    const ways = this.syllabus.waysOf(lessonId);
    return ways.find((e) => e.variant !== undefined && e.variant === this.chosen()) ?? ways[0];
  }
}
