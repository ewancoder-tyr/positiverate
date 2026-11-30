import { Injectable, computed, inject } from '@angular/core';
import { ApiService } from './api.service';
import { LiveService } from './live.service';

/**
 * Which device has the controls. While one does, only it can start an exercise, reposition the aircraft, or change anything,
 * and the others watch. The server enforces it; this says what to show.
 */
@Injectable({ providedIn: 'root' })
export class ControlService {
  private readonly api = inject(ApiService);
  private readonly live = inject(LiveService);
  private readonly state = computed(() => this.live.state()?.control);

  readonly mine = computed(() => this.state()?.mine ?? false);
  /** Another device has the controls. */
  readonly readOnly = computed(() => !!this.state()?.held && !this.state()?.mine);
  /** A description of the device with the controls, such as "an Android tablet". */
  readonly holder = computed(() => this.state()?.holderName ?? 'another device');

  take = () => this.api.takeControl();
  release = () => this.api.releaseControl();
}
