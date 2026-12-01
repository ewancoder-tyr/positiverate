import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ChecklistMarks, progress, view } from '../../checklist';
import { Edits } from '../editing/edits';
import { InstallOffer } from '../install-offer';
import { LIBRARY } from '../library';
import { Preferences } from '../preferences';

@Component({
  selector: 'app-home',
  imports: [RouterLink],
  styleUrl: './home.page.scss',
  template: `
    <header class="top">
      <h1>Checklists</h1>
    </header>
    <main>
      @for (aircraft of fleet(); track aircraft.id) {
        <section class="aircraft">
          <h2>{{ aircraft.name }}</h2>
          <ul>
            @for (checklist of aircraft.checklists; track checklist.id) {
              <li>
                <a [routerLink]="['/', aircraft.id, checklist.id]">
                  <span class="title">{{ checklist.title }}</span>
                  <span class="summary">{{ checklist.summary }}</span>
                  @if (checklist.checked) {
                    <span class="count" [class.complete]="checklist.checked === checklist.total"
                      >{{ checklist.checked }}/{{ checklist.total }}</span
                    >
                  }
                </a>
              </li>
            }
          </ul>
        </section>
      }
      @switch (install.way()) {
        @case ('browser') {
          <button type="button" class="install" (click)="install.install()">Install on this device</button>
        }
        @case ('manual') {
          <p class="install-hint">To install: Share, then Add to Home Screen.</p>
        }
      }
      <p class="fine">For simulator use only. In a real aircraft use its own POH.</p>
    </main>
  `,
})
export class HomePage {
  protected readonly install = inject(InstallOffer);
  private readonly marks = inject(ChecklistMarks);
  private readonly preferences = inject(Preferences);
  private readonly edits = inject(Edits);

  protected readonly fleet = computed(() =>
    LIBRARY.map((aircraft) => ({
      id: aircraft.id,
      name: aircraft.name,
      checklists: aircraft.checklists.map((builtIn) => {
        const checklist = this.edits.of(aircraft.id, builtIn);
        return {
          id: checklist.id,
          title: checklist.title,
          summary: checklist.summary,
          ...progress(
            view(checklist, `${aircraft.id}/${checklist.id}`, this.preferences.variant(aircraft), (key) =>
              this.marks.has(key),
            ),
          ),
        };
      }),
    })),
  );
}
