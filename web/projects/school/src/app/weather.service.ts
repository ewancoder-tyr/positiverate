import { Injectable, inject, signal } from '@angular/core';
import { ApiService, ExerciseSpec } from './api.service';
import { simOf } from './components/parts';

type Weather = NonNullable<ExerciseSpec['weather']>;

/** A wind relative to the runway in use: "straight across the runway from the left". */
function acrossRunway(fromRunwayDeg: number): string {
  const from = ((fromRunwayDeg % 360) + 360) % 360;
  if (from === 90 || from === 270) return `straight across the runway from the ${from === 90 ? 'right' : 'left'}`;
  if (from === 0) return 'down the runway, on the nose';
  if (from === 180) return 'down the runway, on the tail';
  return `from ${Math.round(from > 180 ? 360 - from : from)}° ${from > 180 ? 'left' : 'right'} of the runway`;
}

/** "clear sky, calm wind, smooth air", or "solid cloud around the aircraft, calm wind, smooth air" */
export function weatherSummary(weather: Weather): string {
  const kts = weather.windKt ?? 0;
  const from = String(Math.round(weather.windFromDeg ?? 0) % 360 || 360).padStart(3, '0');
  const direction = weather.windFromRunwayDeg === undefined ? `from ${from}° true` : acrossRunway(weather.windFromRunwayDeg);
  const wind = kts < 0.5 ? 'calm wind' : `wind ${direction} at ${kts.toFixed(0)} kts`;
  return `${weather.cloud ? 'solid cloud around the aircraft' : 'clear sky'}, ${wind}, ${(weather.turbulence ?? 0) > 0 ? 'turbulence' : 'smooth air'}`;
}

/**
 * Setting the weather is separate from placing the aircraft: neither does the other.
 * The weather changes only when the student asks, and they always confirm it.
 */
@Injectable({ providedIn: 'root' })
export class WeatherService {
  private readonly api = inject(ApiService);
  /** True while X-Plane is being asked for the weather and has not yet answered. */
  readonly waiting = signal(false);

  /** The part's own weather when it has one. Resolves to whether it was set. */
  async set(spec: ExerciseSpec, partId?: string): Promise<boolean> {
    const weather = simOf(spec, partId).weather;
    if (!weather) return false;
    const confirmed = window.confirm(
      `Set the weather in X-Plane?\n\nIt becomes: ${weatherSummary(weather)}, at every altitude.\n\n` +
        (weather.cloud
          ? 'The cloud begins 2,000 ft below the aircraft, and no lower than 1,000 ft above the ground, and ends 5,000 ft above the aircraft. Nothing is seen outside while you are in it. '
          : '') +
        'This replaces the weather you have now and takes X-Plane off real-world weather. Your aircraft is not touched, but a change of wind is felt at once, and during a recording it is graded like any other gust. ' +
        'Controllers on a network such as VATSIM work with the real weather, so yours would no longer match theirs.\n\n' +
        'To go back, choose your weather again in X-Plane’s weather settings.',
    );
    if (!confirmed) return false;
    this.waiting.set(true);
    try {
      await this.api.setWeatherAndWait(spec.exerciseId, partId);
    } finally {
      this.waiting.set(false);
    }
    return true;
  }
}
