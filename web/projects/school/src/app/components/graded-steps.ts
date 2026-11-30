import { Component, computed, inject, input, signal } from '@angular/core';
import { ExerciseSpec } from '../api.service';
import { SHOW_LISTEN } from '../features';
import { LiveService } from '../live.service';
import { PartsProgressService } from '../parts-progress.service';
import { ListenLine } from './listen-line';
import { inParts, partsOf } from './parts';
import { StepTargets, stepFor, stepPreview, textTargets, throughoutTargets } from './step-targets';

@Component({
  selector: 'app-graded-steps',
  styleUrl: './graded-steps.scss',
  imports: [ListenLine, StepTargets],
  template: `
    <section class="graded">
      <h2>Steps and targets</h2>
      @if (split()) {
        <p class="muted small">Pass every part in one recording.</p>
        <div class="part-tabs" role="tablist" aria-label="Parts of this lesson">
          @for (p of partTabs(); track p.id) {
            <button type="button" role="tab" class="part-tab" [class.open]="p.open" [class.here]="p.here" [attr.aria-selected]="p.open" (click)="chosen.set(p.id)">
              <span class="mono">{{ p.number }}</span> {{ p.title }}@if (p.passed) { <span class="pass" title="Passed"> ✓</span> }
            </button>
          }
        </div>
      }
      @for (t of shown(); track t.id) {
        @if (t.titled) { <h3>{{ t.title }}</h3> }
        @if (t.opening) {
          <p class="small muted opening">The state this part starts from. Getting there is not graded. Once it is held, the first call comes a few seconds later.</p>
        }
        @if (t.throughout; as all) {
          <div class="whole-task">
            <p class="small muted">Graded throughout this task, whatever the step:</p>
            <app-step-targets [targets]="all" dense />
          </div>
        }
        <ol class="graded-list">
          @for (s of t.steps; track $index) {
            @if (s.heading; as h) { <li class="phase-heading"><span class="eyebrow">{{ h }}</span></li> }
            <li>
              <span class="tick" aria-hidden="true">{{ s.number }}</span>
              <span>
                {{ s.say }}@if (listen) { <app-listen-line [text]="s.say" /> }
                @if (s.targets; as targets) {
                  <app-step-targets [targets]="targets" dense />
                }
              </span>
            </li>
          }
        </ol>
      }
    </section>
  `,
})
export class GradedSteps {
  readonly spec = input.required<ExerciseSpec>();
  private readonly liveService = inject(LiveService);
  private readonly partsProgress = inject(PartsProgressService);

  protected readonly listen = SHOW_LISTEN;

  protected readonly split = computed(() => inParts(this.spec()));

  /** The part the student pressed. Until then the part being flown is open, or the first one not yet passed. */
  protected readonly chosen = signal<string | undefined>(undefined);

  private readonly attempt = computed(() => {
    const live = this.liveService.state()?.attempt;
    return live?.exerciseId === this.spec().exerciseId ? live : undefined;
  });

  /** Only the open part's tasks are listed, so the page is one part long. */
  protected readonly partTabs = computed(() => {
    const attempt = this.attempt();
    const parts = partsOf(this.spec());
    const passed = this.partsProgress.standing(this.spec().exerciseId)().passed;
    const tabs = parts.map((p, i) => ({
      id: p.id,
      number: i + 1,
      title: p.title,
      here: attempt?.partId === p.id,
      passed: passed.has(p.id) || !!attempt?.parts.find((l) => l.partId === p.id)?.passed,
    }));
    const pressed = tabs.find((t) => t.id === this.chosen());
    const open = pressed ?? tabs.find((t) => t.here) ?? tabs.find((t) => !t.passed) ?? tabs[0];
    return tabs.map((t) => ({ ...t, open: t === open }));
  });

  protected readonly shown = computed(() => {
    if (!this.split()) return this.tasks();
    const open = this.partTabs().find((p) => p.open)?.id;
    return this.tasks().filter((t) => t.partId === open);
  });

  protected readonly tasks = computed(() => {
    const parts = partsOf(this.spec());
    return this.spec().tasks.map((task) => {
      const part = parts.find((p) => p.tasks.includes(task.id)) ?? parts[0];
      const own = this.spec().tasks.filter((t) => part.tasks.includes(t.id));
      return {
        id: task.id,
        partId: part.id,
        title: task.title,
        throughout: throughoutTargets(task),
        opening: !!task.opening,
        // A task's own title is shown where its part holds more than one beside the opening.
        titled: parts.length === 1 ? this.spec().tasks.length > 1 : own.filter((t) => !t.opening).length > 1 && !task.opening,
        steps: task.guide.map((g, i) => {
          const step = stepFor(task, g.say, i);
          return {
            say: g.say,
            number: i + 1,
            heading: g.phase && g.phase !== task.guide[i - 1]?.phase ? g.phase : undefined,
            targets: step ? stepPreview(step) : g.goals?.length ? textTargets(g.goals) : undefined,
          };
        }),
      };
    });
  });
}
