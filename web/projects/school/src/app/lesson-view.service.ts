import { Injectable, inject, signal } from '@angular/core';
import { SHOW_LESSON_BACKGROUND } from './features';
import { SettingsService } from './settings.service';

const FULL = 'settings.lessonTheory';

/** How much a lesson page shows on this device: focused (the default), or with theory and background. */
@Injectable({ providedIn: 'root' })
export class LessonViewService {
  private readonly settings = inject(SettingsService);
  /** False while the feature is switched off: the page is then always the focused one. */
  readonly offered = SHOW_LESSON_BACKGROUND;
  readonly showTheory = signal(this.offered && this.settings.flag(FULL, false));

  setShowTheory(shown: boolean): void {
    this.showTheory.set(shown);
    this.settings.save(FULL, shown);
  }
}
