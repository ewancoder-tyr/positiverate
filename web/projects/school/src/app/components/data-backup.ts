import { Component, computed, inject, signal } from '@angular/core';
import { ApiService, BackupSizes } from '../api.service';
import { ControlService } from '../control.service';
import { LiveService } from '../live.service';
import { RequestState } from '../request-state';

const KB = 1_000;
const MB = 1_000_000;
const GB = 1_000_000_000;

export function diskSize(bytes: number): string {
  if (bytes < MB) return `${Math.max(1, Math.round(bytes / KB))} KB`;
  if (bytes < GB) return `${bytes < 10 * MB ? (bytes / MB).toFixed(1) : Math.round(bytes / MB)} MB`;
  return `${(bytes / GB).toFixed(1)} GB`;
}

/**
 * The school keeps everything in its data folder on this computer and has no cloud, so a backup is how progress survives a new system
 * or moves to another computer. The replays are almost all of the size and can stay out.
 */
@Component({
  selector: 'app-data-backup',
  styleUrl: './data-backup.scss',
  template: `
    <section class="panel">
      <h2>Backup</h2>
      <p class="muted small">Your progress is kept only on this computer. Save a backup and keep it with your other files: restore it after reinstalling, or on another computer.</p>
      @if (sizes(); as s) {
        <div class="backup-sizes">
          <span></span><span class="head">On disk</span><span class="head">In the backup</span>
          <span class="what">Progress<span class="muted small">{{ s.recordings }} {{ s.recordings === 1 ? 'recording' : 'recordings' }}, grades, exams, logbook, settings</span></span>
          <span class="mono" data-label="On disk">{{ size(s.progressBytes) }}</span>
          <span class="mono" data-label="In the backup">{{ size(s.progressPackedBytes) }}</span>
          <span class="what">Replays<span class="muted small">telemetry of {{ s.replayFlights }} {{ s.replayFlights === 1 ? 'flight' : 'flights' }}</span></span>
          <span class="mono" data-label="On disk">{{ size(s.replayBytes) }}</span>
          <span class="mono" data-label="In the backup" [class.left-out]="!replays()">{{ replays() ? size(s.replayBytes) : 'left out' }}</span>
        </div>
        <label class="setting">
          <input type="checkbox" id="backup-replays" [checked]="replays()" (change)="replays.set(!replays())" />
          <span>
            <b>Include replays</b>
            <span class="muted small">Without them, every pass, grade, and logbook entry is kept, but those recordings have no replay or charts and can’t be reassessed.</span>
          </span>
        </label>
        <div class="debrief-actions">
          @if (recording()) {
            <button type="button" class="primary" disabled>Save backup</button>
            <span class="small muted">End the exercise in progress first.</span>
          } @else {
            <a class="primary" [href]="url()" download>Save backup ({{ size(total()) }})</a>
          }
        </div>
      } @else {
        <p class="muted small">{{ requests.error() ?? 'Measuring your data…' }}</p>
      }

      <h3>Restore</h3>
      <p class="muted small">Replaces all your progress here with the backup’s. What is here now is saved aside first, as a backup you can restore.</p>
      <input #file type="file" accept=".zip,application/zip" hidden (change)="restore(file)" />
      <button type="button" class="ghost" [disabled]="control.readOnly() || recording() || restoring.busy()" (click)="file.click()">{{ restoring.busy() ? 'Restoring…' : 'Restore from a backup' }}</button>
      @if (restoring.error(); as e) { <p class="problem small" role="alert">{{ e }}</p> }
    </section>
  `,
})
export class DataBackup {
  private readonly api = inject(ApiService);
  private readonly live = inject(LiveService);
  protected readonly control = inject(ControlService);
  protected readonly requests = new RequestState();
  protected readonly restoring = new RequestState();

  protected readonly sizes = signal<BackupSizes | null>(null);
  protected readonly replays = signal(true);
  protected readonly recording = computed(() => !!this.live.state()?.attempt);
  protected readonly url = computed(() => this.api.backupUrl(this.replays()));
  protected readonly total = computed(() => {
    const s = this.sizes();
    return s ? s.progressPackedBytes + (this.replays() ? s.replayBytes : 0) : 0;
  });
  protected readonly size = diskSize;

  constructor() {
    void this.requests.run(async () => this.sizes.set(await this.api.backupSizes()));
  }

  protected async restore(input: HTMLInputElement): Promise<void> {
    const backup = input.files?.[0];
    // The same file can be chosen again after a refusal.
    input.value = '';
    if (!backup) return;
    if (!window.confirm(`Restore ${backup.name}?\n\nThis replaces all your progress, recordings, and logbook here with the backup’s. What is here now is saved aside first.`)) return;

    await this.restoring.run(async () => {
      const r = await this.api.restoreBackup(backup);
      const without = r.flightsWithoutReplays ? `\n\n${r.flightsWithoutReplays} ${r.flightsWithoutReplays === 1 ? 'flight came' : 'flights came'} without replays.` : '';
      window.alert(`Restored ${r.recordings} ${r.recordings === 1 ? 'recording' : 'recordings'} from a backup of ${new Date(r.madeAt).toLocaleString()}.${without}\n\nWhat was here before is saved in:\n${r.keptAside}`);
      window.location.assign('/');
    });
  }
}
