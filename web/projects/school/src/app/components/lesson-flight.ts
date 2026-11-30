import { DebriefLessons } from '../debrief-lessons.service';
import { Component, computed, effect, inject, input, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { ExerciseSpec } from '../api.service';
import { LiveService } from '../live.service';
import { PartsProgressService } from '../parts-progress.service';
import { RecordingService } from '../recording.service';
import { LessonFlying } from './lesson-flying';
import { LessonStart } from './lesson-start';

/** Before a recording the way to begin one, during it only the step being flown. When the recording it was following ends, its debrief opens. */
@Component({
  selector: 'app-lesson-flight',
  imports: [LessonStart, LessonFlying],
  host: { class: 'recorder' },
  template: `
    @if (setUpProblem(); as note) { <p class="problem">{{ note }}</p> }
    @if (failureProblem(); as note) { <p class="problem">{{ note }}</p> }
    @if (recording(); as a) {
      <app-lesson-flying [spec]="spec()" [attempt]="a" />
    } @else {
      <app-lesson-start [spec]="spec()" [setup]="setup()" />
    }
  `,
  styleUrl: './lesson-flight.scss',
})
export class LessonFlight {
  readonly spec = input.required<ExerciseSpec>();
  /** What must be so before the lesson is begun, in the lesson's own words. */
  readonly setup = input<string[]>([]);

  private readonly live = inject(LiveService);
  private readonly router = inject(Router);
  private readonly lessons = inject(DebriefLessons);
  private readonly recordings = inject(RecordingService);
  private readonly partsProgress = inject(PartsProgressService);

  /** The recording being followed, so its debrief opens when it ends. */
  private watching: string | null = null;

  /** The recording in progress, when it is of this exercise. */
  protected readonly recording = computed(() => {
    const attempt = this.live.state()?.attempt;
    return attempt?.exerciseId === this.spec().exerciseId ? attempt : undefined;
  });

  /** What went wrong when the school last placed the aircraft, such as an engine that would not start. */
  protected readonly setUpProblem = computed(() => {
    const note = this.live.state()?.setUp;
    return note && !note.ok ? note.note : null;
  });

  /** Set when a system could not be failed or repaired for the recording: the lesson then isn't what it says it is. */
  protected readonly failureProblem = computed(() => {
    const note = this.live.state()?.failure;
    return note && !note.ok ? note.note : null;
  });

  constructor() {
    effect(() => {
      const spec = this.spec();
      const id = this.recording()?.id;
      untracked(() => {
        // A recording that has just begun or ended changes how the parts stand.
        void this.partsProgress.refresh(spec);
        if (id) {
          this.watching = id;
        } else if (this.watching) {
          const finished = this.watching;
          this.watching = null;
          if (finished !== this.recordings.canceling() && finished !== this.recordings.continuing()) {
            this.lessons.remember(finished, spec.exerciseId);
            void this.router.navigate(['/attempts', finished]);
          }
        }
      });
    });
  }
}
