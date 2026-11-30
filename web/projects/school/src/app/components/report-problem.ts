import { Component, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { ApiService, ProblemReportRequest, ReportChoices, ReportableRecording } from '../api.service';
import { RequestState } from '../request-state';

const REVOKE_AFTER_MS = 60_000;

/** The recording a debrief's address names, when the page is one. */
export function recordingOnPage(url: string): string | null {
  return /^\/attempts\/([^/?#]+)/.exec(url)?.[1] ?? null;
}

/** The recording a report takes unless the student chooses another: the one in progress, then the one on the page. */
export function recordingToReport(recordings: ReportableRecording[], url: string): string {
  return recordings.find((r) => r.running)?.id ?? recordingOnPage(url) ?? '';
}

/**
 * A problem leaves the school only on the student's press: sent to where the school's settings say, or saved as a file when they say nowhere
 * or the student prefers it.
 * The link is on every page, so it is at hand in the middle of a recording, which goes on while the report is made.
 */
@Component({
  selector: 'app-report-problem',
  styleUrl: './report-problem.scss',
  template: `
    <button type="button" class="open" (click)="open()">Report a problem</button>
    <dialog #dialog aria-labelledby="report-title">
      <form (submit)="$event.preventDefault(); sendsTo() ? send() : save()">
        <h2 id="report-title">Report a problem</h2>
        <p class="muted small">
          A report holds what you write, the page you are on, the recording you choose with its replay and the files of its course, the flight connected right now, your strictness setting, and the versions of the school, your courses, and your operating system. Your progress, logbook, and name stay out of it.
          @if (sendsTo(); as host) { Sending delivers it to me at {{ host }}, and nowhere else. } @else { Nothing is sent from here: you get a file. }
        </p>
        <label for="report-description">What went wrong?</label>
        <textarea id="report-description" rows="6" maxlength="5000" required [value]="description()" (input)="description.set($any($event.target).value)" placeholder="What you did, what happened, and what you expected."></textarea>
        <label for="report-recording">Recording</label>
        <select id="report-recording" [value]="recording()" (change)="recording.set($any($event.target).value)">
          <option value="">None</option>
          @for (r of offered(); track r.id) {
            <option [value]="r.id" [selected]="r.id === recording()">{{ r.label }}</option>
          }
        </select>
        @if (running()) { <p class="muted small">The recording in progress goes in as far as it has been flown, and carries on.</p> }
        @if (requests.error(); as e) { <p class="problem small" role="alert">{{ e }}</p> }
        @if (done(); as d) { <p class="done small" role="status">{{ d }}</p> }
        <div class="actions">
          @if (sendsTo()) {
            <button type="submit" class="primary" [disabled]="requests.busy() || !description().trim()">{{ sending() ? 'Sending…' : 'Send the report' }}</button>
            <button type="button" class="ghost" [disabled]="requests.busy() || !description().trim()" (click)="save()">Save as a file</button>
          } @else {
            <button type="submit" class="primary" [disabled]="requests.busy() || !description().trim()">Save the report file</button>
          }
          <button type="button" class="ghost" (click)="dialog.close()">Close</button>
        </div>
      </form>
    </dialog>
  `,
})
export class ReportProblem {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  protected readonly requests = new RequestState();

  protected readonly choices = signal<ReportChoices | null>(null);
  protected readonly description = signal('');
  protected readonly recording = signal('');
  /** What became of the report, once it is sent or saved. */
  protected readonly done = signal<string | null>(null);
  protected readonly sending = signal(false);
  protected readonly sendsTo = computed(() => this.choices()?.sendsTo ?? null);

  protected readonly offered = computed(() => {
    const recordings = this.choices()?.recordings ?? [];
    const listed = recordings.map((r) => ({ id: r.id, label: `${r.title ?? r.exerciseId}, ${r.running ? 'in progress' : new Date(r.startedAt).toLocaleString()}` }));
    const here = recordingOnPage(this.router.url);
    // An older recording than the list reaches can still be the one on the page.
    return here && !recordings.some((r) => r.id === here) ? [{ id: here, label: 'The recording on this page' }, ...listed] : listed;
  });
  protected readonly running = computed(() => !!this.choices()?.recordings.some((r) => r.running && r.id === this.recording()));

  protected async open(): Promise<void> {
    this.done.set(null);
    this.requests.error.set(null);
    this.dialog().nativeElement.showModal();
    // The dialog is usable at once: the list of recordings only adds to it.
    const choices = await this.api.reportChoices().catch(() => null);
    this.choices.set(choices);
    this.recording.set(recordingToReport(choices?.recordings ?? [], this.router.url));
  }

  protected async send(): Promise<void> {
    this.done.set(null);
    this.sending.set(true);
    await this.requests.run(async () => {
      const sent = await this.api.sendProblemReport(this.request());
      this.done.set(`Sent, as ${sent.id}. Thank you.`);
      // The same words are not sent twice by a second press.
      this.description.set('');
    });
    this.sending.set(false);
  }

  protected async save(): Promise<void> {
    this.done.set(null);
    await this.requests.run(async () => {
      const file = await this.api.problemReport(this.request());
      const link = document.createElement('a');
      link.href = URL.createObjectURL(file.archive);
      link.download = file.name;
      link.click();
      // Not at once: a browser may only begin reading the file after this returns.
      setTimeout(() => URL.revokeObjectURL(link.href), REVOKE_AFTER_MS);
      this.done.set(`Saved as ${file.name}.`);
    });
  }

  private request(): ProblemReportRequest {
    return { description: this.description(), attemptId: this.recording() || undefined, page: this.router.url };
  }
}
