import { RouterLink } from '@angular/router';
import { Component, computed, inject, signal } from '@angular/core';
import { ApiService, DevicesResponse, ProfileSettings, XPlaneFolderStatus } from '../api.service';
import { ControlService } from '../control.service';
import { VoiceControls } from '../components/voice-controls';
import { QuitSchool } from '../components/quit-school';
import { DataBackup } from '../components/data-backup';
import { LessonViewService } from '../lesson-view.service';
import { LiveService } from '../live.service';
import { RecordingService } from '../recording.service';
import { ProgressService } from '../progress.service';
import { SettingsService } from '../settings.service';

const CATEGORIES = [
  { id: 'altitude', label: 'Altitude' },
  { id: 'speed', label: 'Airspeed' },
  { id: 'attitude', label: 'Pitch and bank' },
  { id: 'heading', label: 'Heading' },
  { id: 'smoothness', label: 'Smoothness' },
  { id: 'duration', label: 'Time held' },
];

@Component({
  selector: 'app-profile',
  styleUrl: './profile.page.scss',
  imports: [RouterLink, VoiceControls, QuitSchool, DataBackup],
  template: `
    <header class="page-head">
      <h1>Profile</h1>
    </header>

    <section class="panel">
      <h2>Grading strictness</h2>
      @if (settings(); as s) {
        <p class="muted small">Each number multiplies how much error is allowed. 1 is the standard, higher is more forgiving, lower is stricter. New recordings use the selected profile, and older ones can be regraded from their debrief.</p>
        <div class="profile-tabs" role="radiogroup" aria-label="Active profile">
          @for (p of s.profiles; track p.id) {
            <button type="button" [class.on]="s.active === p.id" [attr.aria-pressed]="s.active === p.id" (click)="activate(p.id)">{{ p.name }}</button>
          }
        </div>
        @if (active(); as p) {
          <div class="multipliers">
            @for (c of categories; track c.id) {
              <label>
                <span>{{ c.label }}</span>
                <input class="mono" type="number" min="0.1" max="5" step="0.1" [value]="p.multipliers[c.id] ?? 1" (change)="update(c.id, $event)" />
              </label>
            }
          </div>
        }
        <label class="setting hardcore">
          <input type="checkbox" id="hardcore" [checked]="!!s.hardcore" (change)="setHardcore(!s.hardcore)" />
          <span>
            <b>Hardcore mode: no slips</b>
            <span class="muted small">Off: once a step's hold has begun, a slip outside any of its targets for up to three seconds (less in a short hold) doesn't start the hold again. The slip is still recorded, and the graded limits still apply to it. On: any moment outside a target starts the hold again, and an exercise's own longer allowances are off too.</span>
          </span>
        </label>
        <div class="debrief-actions">
          <button type="button" class="ghost" (click)="reset()">Reset all profiles</button>
          @if (saved()) { <span class="small muted">Saved.</span> }
        </div>
      } @else {
        <p class="muted small">{{ error() ?? 'Loading.' }}</p>
      }
      @if (settings() && error(); as e) { <p class="problem small">{{ e }}</p> }
    </section>

    @if (folder(); as f) {
      <section class="panel">
        <h2>X-Plane folder</h2>
        <p class="muted small">Needed for runway-based guidance and for placing the aircraft at an airport. This is the folder that contains X-Plane.exe, or the X-Plane program on Linux.</p>
        <p class="small" [class.problem]="!f.airports && !f.loading">
          @if (f.loading) { Reading airports… } @else if (f.airports) { Found {{ f.airports.toLocaleString() }} airports in <span class="mono folder-path">{{ f.path }}</span>. } @else { X-Plane was not found. Enter its folder below. }
        </p>
        <div class="folder-row">
          <input class="mono" type="text" aria-label="X-Plane folder" spellcheck="false" [value]="folderInput()" (input)="folderInput.set($any($event.target).value)" placeholder="C:\\X-Plane 12" />
          <button type="button" class="ghost" [disabled]="!folderInput().trim()" (click)="saveFolder(folderInput())">Save</button>
          <button type="button" class="ghost" (click)="saveFolder('')">Find automatically</button>
        </div>
        @if (folderError(); as e) { <p class="problem small">{{ e }}</p> }
      </section>
    }

    <section class="panel">
      <h2>Other devices</h2>
      <p class="muted small">A phone, tablet, or another computer on the same network can open the school and follow a flight from there. Every device shows the same flight, the same exercise in progress, and the same course progress.</p>
      @if (devices(); as d) {
        @if (!d.open) {
          <p class="small">The school answers only on this computer. To open it to your network, set <span class="mono">Urls</span> to <span class="mono">http://*:4300</span> in <span class="mono">appsettings.json</span> and start the school again. There is no login, so anyone on that network can then open it and use it: do this only on a network you trust.</p>
        } @else if (d.urls.length) {
          <p class="small">There is no login, so anyone on your network can open it. On the other device, open:</p>
          <ul class="device-urls mono">
            @for (url of d.urls; track url) { <li><a [href]="url">{{ url }}</a></li> }
          </ul>
        } @else {
          <p class="small muted">This computer has no network address at the moment.</p>
        }
      }
      <h3>Controls</h3>
      <p class="muted small">Normally every device can start an exercise, reposition the aircraft, and change settings. Take control on one, and it is the only one that can: the others only watch, so a stray tap on a tablet does nothing. Give the controls back on the same device. Restarting the school also frees them.</p>
      @if (control.readOnly()) {
        <p class="small">This device is read-only: the controls are with {{ control.holder() }}.</p>
      } @else if (control.mine()) {
        <p class="small">This device has the controls. The others are read-only.</p>
        <button type="button" class="ghost control-button" (click)="control.release()">Release the controls</button>
      } @else {
        <button type="button" class="ghost control-button" (click)="control.take()">Take control on this device</button>
      }
    </section>

    <section class="panel">
      <h2>In flight</h2>
      <p class="muted small">The instructor’s voice on this device. With two devices open, turn it off on one. Which voice speaks is chosen for each course, on the <a class="inline" routerLink="/courses">Courses</a> page.</p>
      <app-voice-controls />
      <label class="setting auto-end">
        <input type="checkbox" id="auto-end" [checked]="progress.autoEnd()" [disabled]="control.readOnly()" (change)="recordings.setAutoEnd(!progress.autoEnd(), live.state()?.attempt?.id)" />
        <span>
          <b>End a recording automatically</b>
          <span class="muted small">On: a recording ends by itself 20 s after everything in it is done, and its debrief opens. Off: it runs until you press End and debrief.</span>
        </span>
      </label>
      <label class="setting">
        <input type="checkbox" id="cues" [checked]="progress.cues()" [disabled]="control.readOnly()" (change)="progress.setCues(!progress.cues())" />
        <span>
          <b>The instructor says what to fix</b>
          <span class="muted small">On: when a target has been missed for a few seconds, the instructor names it, such as “Altitude. You are low.” Never while you are getting established in level flight, and never with help hidden in flight, as at level 5. It applies from the next recording.</span>
        </span>
      </label>
    </section>

    <section class="panel">
      <h2>Progression</h2>
      <label class="setting">
        <input type="checkbox" id="lock-stages" [checked]="progress.lockStages()" (change)="progress.setLockStages(!progress.lockStages())" />
        <span>
          <b>Lock exercises until the previous ones are done</b>
          <span class="muted small">On: exercises open one at a time, as each earlier one is marked as done. Off: every exercise is open, and the order is a suggestion.</span>
        </span>
      </label>
      <label class="setting">
        <input type="checkbox" id="hide-mastery" [checked]="progress.hideMastery()" [disabled]="control.readOnly()" (change)="progress.setHideMastery(!progress.hideMastery())" />
        <span>
          <b>Show only passed or not passed</b>
          <span class="muted small">Off: a passed lesson shows its five levels, from Passed to Mastery, each a pass at tighter limits. One pass is all the course asks for. On: the levels are hidden.</span>
        </span>
      </label>
    </section>

    @if (view.offered) {
    <section class="panel">
      <h2>Lesson pages</h2>
      <label class="setting">
        <input type="checkbox" id="show-theory" [checked]="view.showTheory()" (change)="view.setShowTheory(!view.showTheory())" />
        <span>
          <b>Show theory and background (WIP)</b>
          <span class="muted small">Off: a lesson shows what to do, why, the set-up, and the graded steps. On: it adds the background, the wider topics, the written procedure, common mistakes, and the instructor notes. This part is unfinished: it was drafted with AI and has not been reviewed yet. Kept on this device, and also offered on every lesson page.</span>
        </span>
      </label>
    </section>
    }

    <app-data-backup />

    <app-quit-school />

    <section class="panel danger-zone">
      <h2>Clear all data</h2>
      <p class="muted small">Permanently deletes all flight recordings, attempts and debriefs, your logbook, your strictness profiles, and your exercise progress.</p>
      <button type="button" class="danger" [disabled]="clearing()" (click)="clearAll()">Clear all data</button>
      @if (clearError(); as e) { <p class="problem small">{{ e }}</p> }
    </section>
  `,
})
export class ProfilePage {
  protected readonly progress = inject(ProgressService);
  protected readonly control = inject(ControlService);
  protected readonly view = inject(LessonViewService);
  protected readonly recordings = inject(RecordingService);
  protected readonly live = inject(LiveService);
  private readonly api = inject(ApiService);
  private readonly browserSettings = inject(SettingsService);

  protected readonly categories = CATEGORIES;
  protected readonly settings = signal<ProfileSettings | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected readonly clearing = signal(false);
  protected readonly clearError = signal<string | null>(null);
  protected readonly folder = signal<XPlaneFolderStatus | null>(null);
  protected readonly folderInput = signal('');
  protected readonly folderError = signal<string | null>(null);
  /** Null until the server has answered. */
  protected readonly devices = signal<DevicesResponse | null>(null);
  protected readonly active = computed(() => this.settings()?.profiles.find((p) => p.id === this.settings()?.active));

  constructor() {
    this.api.profile().then((s) => this.settings.set(s), () => this.error.set('The server isn’t running, so strictness can’t be changed right now.'));
    // The request fails when this server has no connector, and the panel is then not shown.
    void this.showFolder();
    this.api.devices().then((d) => this.devices.set(d), () => this.devices.set(null));
  }

  private async showFolder(): Promise<void> {
    try {
      const status = await this.api.xplaneFolder();
      this.folder.set(status);
      this.folderInput.set(status.path ?? '');
      if (status.loading) setTimeout(() => void this.showFolder(), 1000);
    } catch {
      this.folder.set(null);
    }
  }

  protected async saveFolder(path: string): Promise<void> {
    this.folderError.set(null);
    try {
      await this.api.setXPlaneFolder(path.trim());
      await this.showFolder();
    } catch (e) {
      this.folderError.set((e as Error).message);
    }
  }

  private async save(next: ProfileSettings): Promise<void> {
    this.error.set(null);
    try {
      this.settings.set(await this.api.saveProfile(next));
      this.saved.set(true);
    } catch (e) {
      this.error.set((e as Error).message);
    }
  }

  protected setHardcore(hardcore: boolean): void {
    void this.save({ ...this.settings()!, hardcore });
  }

  protected activate(id: string): void {
    void this.save({ ...this.settings()!, active: id });
  }

  protected update(category: string, event: Event): void {
    const value = Number((event.target as HTMLInputElement).value);
    const settings = this.settings()!;
    void this.save({
      ...settings,
      profiles: settings.profiles.map((p) => (p.id === settings.active ? { ...p, multipliers: { ...p.multipliers, [category]: value } } : p)),
    });
  }

  protected async clearAll(): Promise<void> {
    if (!window.confirm('Clear all data?\n\nThis deletes every flight recording, attempt, debrief, and logbook entry, along with your strictness profiles and exercise progress.')) return;
    if (!window.confirm('Are you absolutely sure?\n\nThis is permanent and cannot be undone.')) return;

    this.clearing.set(true);
    this.clearError.set(null);
    try {
      const result = await this.api.clearAllData();
      this.browserSettings.clearAll();
      if (result.keptLiveFlight) window.alert('All data was cleared. The flight currently connected to X-Plane is still being recorded, so it was kept.');
      window.location.assign('/');
    } catch (e) {
      this.clearError.set((e as Error).message);
      this.clearing.set(false);
    }
  }

  protected async reset(): Promise<void> {
    this.settings.set(await this.api.resetProfile());
    this.saved.set(true);
  }
}
