import { Component, DestroyRef, ElementRef, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { flyView } from '../components/fly-view';
import { LevelBadge } from '../components/level-badge';
import { StepTargets } from '../components/step-targets';
import { SCHOOL } from 'ui';
import { FlyPipService } from '../fly-pip.service';
import { ControlService } from '../control.service';
import { LiveService } from '../live.service';
import { RecordingService } from '../recording.service';
import { RequestState } from '../request-state';
import { SyllabusService } from '../syllabus.service';
import { VariantService } from '../variant.service';

/** The Document Picture-in-Picture API (Chromium only). */
interface DocumentPictureInPicture {
  requestWindow(options: { width: number; height: number }): Promise<Window>;
}

const SMALL_WINDOW = { width: 440, height: 400 };

/**
 * The in-flight view: the step being flown, each target against its reading, and the hold time, readable at a glance.
 * It follows whatever exercise is being recorded, so it needs no buttons: on a phone or tablet, in a narrow window beside the sim,
 * or floating on top of it.
 */
@Component({
  selector: 'app-fly-page',
  styleUrl: './fly.page.scss',
  imports: [RouterLink, StepTargets, LevelBadge],
  template: `
    <div #host class="fly-host">
      <article #card class="fly">
        <header class="fly-head">
          <a class="back" [routerLink]="lesson() ? ['/exercises', lesson()!.id] : '/'">‹ {{ title() }}</a>
          <span class="link-state small" [class.on]="state()?.connected"><i></i>{{ status() }}</span>
        </header>

        @if (view(); as v) {
          @if (level() > 1) { <app-level-badge class="level" [level]="level()" /> }
          <p class="eyebrow place">{{ v.place }}</p>
          <p class="say" [class.done]="v.done" [class.failed]="v.failed">{{ v.say }}</p>
          <app-step-targets [targets]="v.targets" />
          @if (v.confirm; as c) {
            <button type="button" class="primary done-step" [disabled]="requests.busy() || control.readOnly()" (click)="done(c.taskId, c.stepId)">Done, next</button>
          }
          @if (v.next) { <p class="upcoming muted">Next: {{ v.next }}</p> }
        } @else {
          <p class="say idle">No exercise is being recorded.</p>
          <p class="muted">Begin one from its lesson page. This view follows it by itself, on every device.</p>
        }
        @if (ended(); as id) { <p class="ended"><a [routerLink]="['/attempts', id]">The recording has ended. Open the debrief ›</a></p> }

      </article>
      @if (floating()) { <p class="muted away">Shown in the small window. Close that window to bring it back here.</p> }
    </div>

    <footer class="fly-tools">
      <button type="button" class="ghost" (click)="pip.open(lesson()?.id)">Float the overlay</button>
      @if (hasSmallWindow) { <button type="button" class="ghost" [disabled]="floating()" (click)="openSmallWindow()">Separate small window</button> }
      <p class="small muted">Floats the step and its targets over the sim, for flying on one screen. Run the sim windowed or borderless: nothing can float over an exclusive full screen.</p>
      @if (pipProblem(); as p) { <p class="small problem">{{ p }}</p> }
    </footer>
  `,
})
export class FlyPage {
  /** Shown before anything is recorded. A recording in progress wins. */
  readonly id = input<string>();

  private readonly live = inject(LiveService);
  private readonly recordings = inject(RecordingService);
  protected readonly control = inject(ControlService);
  protected readonly requests = new RequestState();
  private readonly syllabus = inject(SyllabusService);
  private readonly variants = inject(VariantService);
  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host');
  private readonly card = viewChild.required<ElementRef<HTMLElement>>('card');

  private readonly smallWindows = (window as { documentPictureInPicture?: DocumentPictureInPicture }).documentPictureInPicture;
  protected readonly hasSmallWindow = !!this.smallWindows;
  protected readonly pip = inject(FlyPipService);
  protected readonly state = this.live.state;
  protected readonly floating = signal(false);
  protected readonly pipProblem = signal<string | null>(null);
  /** The recording that was being followed and is now over, for the link to its debrief. */
  protected readonly ended = signal<string | null>(null);

  private watching: string | null = null;
  private smallWindow?: Window;

  private readonly exerciseId = computed(() => this.state()?.attempt?.exerciseId ?? this.id());
  protected readonly lesson = computed(() => this.syllabus.exerciseById(this.exerciseId() ?? ''));
  protected readonly title = computed(() => this.lesson()?.title ?? SCHOOL);

  protected readonly level = computed(() => this.state()?.attempt?.level ?? 1);

  protected readonly view = computed(() => {
    const recorded = this.state()?.attempt?.exerciseId;
    // Before a recording, the way of the lesson the student has chosen.
    const spec = recorded ? this.syllabus.spec(recorded) : this.variants.wayFor(this.syllabus.lessonOf(this.id() ?? ''));
    return spec ? flyView(spec, this.state()?.attempt) : null;
  });

  protected readonly status = computed(() => {
    if (this.live.serverDown()) return 'Server not running';
    const state = this.state();
    if (!state) return 'Checking';
    if (!state.connected) return 'X-Plane not connected';
    const attempt = state.attempt;
    if (!attempt) return 'Not recording';
    const last = attempt.drillScores?.at(-1);
    return `Recording · ${attempt.elapsedS.toFixed(0)} s${attempt.tryNumber > 1 ? ` · try ${attempt.tryNumber}` : ''}${last !== undefined ? ` · last ${last.toFixed(0)}` : ''}`;
  });

  constructor() {
    effect(() => {
      const attempt = this.state()?.attempt;
      untracked(() => {
        if (attempt) {
          this.watching = attempt.id;
          this.ended.set(null);
        } else if (this.watching) {
          this.ended.set(this.watching);
          this.watching = null;
        }
      });
    });
    inject(DestroyRef).onDestroy(() => {
      this.smallWindow?.close();
    });
  }

  /** Ends a step that waits for the student's word: the one thing this view changes, since such a step can't advance otherwise. */
  protected done(taskId: string, stepId: string): Promise<boolean> {
    const attempt = this.state()?.attempt;
    return this.requests.run(async () => {
      if (attempt) await this.recordings.skipStep(attempt.id, taskId, stepId);
    });
  }

  /** Sharper than the floating video, and it reflows, but only some browsers have it, and a tiling window manager treats it as one more window. */
  protected async openSmallWindow(): Promise<void> {
    this.pipProblem.set(null);
    try {
      if (this.smallWindows) await this.floatPage(this.smallWindows);
    } catch (e) {
      this.pipProblem.set(`It couldn’t be opened: ${(e as Error).message}`);
    }
  }

  /** Moves the view's element into the small window, where it stays live. The page's stylesheets are copied over. */
  private async floatPage(own: DocumentPictureInPicture): Promise<void> {
    const small = await own.requestWindow(SMALL_WINDOW);
    for (const sheet of Array.from(document.styleSheets)) {
      if (sheet.href) {
        const link = small.document.createElement('link');
        link.rel = 'stylesheet';
        link.href = sheet.href;
        small.document.head.append(link);
      } else {
        const style = small.document.createElement('style');
        style.textContent = Array.from(sheet.cssRules, (rule) => rule.cssText).join('\n');
        small.document.head.append(style);
      }
    }
    small.document.title = SCHOOL;
    small.document.body.style.padding = '12px 14px';
    small.document.body.append(this.card().nativeElement);
    this.smallWindow = small;
    this.floating.set(true);
    small.addEventListener('pagehide', () => {
      this.host().nativeElement.prepend(this.card().nativeElement);
      this.smallWindow = undefined;
      this.floating.set(false);
    });
  }
}
