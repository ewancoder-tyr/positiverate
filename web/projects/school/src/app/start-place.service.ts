import { Injectable, inject } from '@angular/core';
import { ApiService, ExerciseSpec } from './api.service';

/**
 * A few lessons name a particular place they can be begun at. Going there is never done for the student: it loads a new flight
 * in the sim, so it happens only when they press for it and confirm it.
 */
@Injectable({ providedIn: 'root' })
export class StartPlaceService {
  private readonly api = inject(ApiService);

  /** Resolves to whether the new flight was asked for. */
  async go(spec: ExerciseSpec): Promise<boolean> {
    const place = spec.startPlace;
    if (!place) return false;
    const confirmed = window.confirm(
      `Start a new flight in X-Plane?\n\nYour aircraft is placed at ${place.name}, cold and dark: engine stopped, everything off.\n\n` +
        'This ends the flight you have in X-Plane now and loads a new one, which takes a while. A recording in progress is ended. ' +
        'The weather and the time of day stay as you have them.\n\n' +
        'This lesson can be flown at any airport. Choose this only if you want to fly it at this one.',
    );
    if (!confirmed) return false;
    await this.api.startAtPlaceAndWait(spec.exerciseId);
    return true;
  }
}
