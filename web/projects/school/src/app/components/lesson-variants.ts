import { Component, computed, inject, input } from '@angular/core';
import { SyllabusService } from '../syllabus.service';
import { VariantService } from '../variant.service';

/** The ways a lesson can be flown, such as on a steam-gauge panel or a G1000. Shown only for a lesson that has more than one; a pass of any passes the lesson. */
@Component({
  selector: 'app-lesson-variants',
  template: `
    @if (ways().length > 1) {
      <div class="variants">
        <div class="seg" role="group" aria-label="Panel">
          @for (w of ways(); track w.exerciseId) {
            <button type="button" [class.on]="w.exerciseId === chosen()" [attr.aria-pressed]="w.exerciseId === chosen()" (click)="variants.choose(w.variant!)">{{ w.variant }}</button>
          }
        </div>
        <p class="muted small">The one you fly. Either passes the lesson.</p>
      </div>
    }
  `,
  styleUrl: './lesson-variants.scss',
})
export class LessonVariants {
  readonly lesson = input.required<string>();
  private readonly syllabus = inject(SyllabusService);
  protected readonly variants = inject(VariantService);

  protected readonly ways = computed(() => this.syllabus.waysOf(this.lesson()));
  protected readonly chosen = computed(() => this.variants.wayFor(this.lesson())?.exerciseId);
}
