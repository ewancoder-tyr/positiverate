import { Component, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthoringApi } from './authoring-api';
import { AUTHORING_HOST } from './authoring-host';
import { AuthoringState, StartDraftRequest } from './contracts';
import { StartCourse } from './start-course';

@Component({
  selector: 'app-authoring-home',
  styleUrl: './authoring-home.page.scss',
  imports: [RouterLink, StartCourse],
  template: `
    <a class="back small" [routerLink]="host.back.link">← {{ host.back.label }}</a>
    <header class="page-head">
      <h1>Make a course</h1>
      <p class="lede">A course you work on is kept apart from the school’s courses. It gets into the school when you try it.</p>
    </header>

    @if (state(); as s) {
      @if (s.drafts.length) {
        <ul class="drafts">
          @for (d of s.drafts; track d.id) {
            <li>
              <a class="draft" [routerLink]="[d.id]">
                <b>{{ d.title }}</b>
                <span class="mono small muted">{{ d.id }}@if (d.version) { · version {{ d.version }} }</span>
              </a>
            </li>
          }
        </ul>
      } @else {
        <p class="empty muted">No course is being worked on.</p>
      }

      <section class="panel">
        <h2>Start a course</h2>
        <app-start-course [courses]="s.courses" [from]="from()" [disabled]="busy()" (start)="start($event)" />
        @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
      </section>
    } @else if (problem(); as p) {
      <p class="problem" role="alert">{{ p }}</p>
    } @else {
      <p class="muted" role="status">Standby, reading the courses…</p>
    }
  `,
})
export class AuthoringHomePage {
  /** The installed course to offer a copy of, from `?from=`. */
  readonly from = input<string>();

  protected readonly host = inject(AUTHORING_HOST);
  private readonly api = inject(AuthoringApi);
  private readonly router = inject(Router);
  protected readonly state = signal<AuthoringState | null>(null);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);

  constructor() {
    this.api.state().then(
      (state) => this.state.set(state),
      (e: Error) => this.problem.set(e.message),
    );
  }

  protected async start(request: StartDraftRequest): Promise<void> {
    this.busy.set(true);
    this.problem.set(null);
    try {
      const started = await this.api.start(request);
      await this.router.navigate([this.router.url.split('?')[0], started.id]);
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }
}
