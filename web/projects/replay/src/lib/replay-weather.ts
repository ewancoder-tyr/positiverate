import { Component, computed, input } from '@angular/core';
import { ReplaySample } from './replay-sample';
import { WIND_COLOR } from './wind-arrow';
import { cloudLayers, inchesOfMercury, verticalAirFpm, windComponents, windFrom } from './weather';

@Component({
  selector: 'app-replay-weather',
  styleUrl: './replay-weather.scss',
  template: `
    <dl class="replay-weather mono">
      @if (wind(); as w) {
        <div><dt><i [style.background]="color"></i>Wind</dt><dd>{{ w.kt ? pad(w.fromDeg) + '° true, ' + round(w.kt) + ' kt' : 'Calm' }}</dd></div>
        @if (components(); as c) {
          <div><dt>{{ c.headwind >= 0 ? 'Headwind' : 'Tailwind' }}</dt><dd>{{ round(abs(c.headwind)) }} kt</dd></div>
          <div><dt>Crosswind</dt><dd>{{ round(abs(c.crosswind)) }} kt{{ round(abs(c.crosswind)) ? (c.crosswind > 0 ? ' from right' : ' from left') : '' }}</dd></div>
        }
      }
      @if (verticalAir(); as v) { <div><dt>{{ v > 0 ? 'Rising air' : 'Sinking air' }}</dt><dd>{{ round(abs(v)) }} fpm</dd></div> }
      @let s = sample();
      @if (s.outsideAirTempC !== undefined && s.outsideAirTempC !== null) { <div class="sep"><dt>Temperature</dt><dd>{{ round(s.outsideAirTempC) }} °C</dd></div> }
      @if (s.qnhHpa) { <div><dt>Altimeter</dt><dd>{{ inHg(s.qnhHpa) }} inHg</dd></div> }
      @if (s.visibilitySm !== undefined && s.visibilitySm !== null) { <div><dt>Visibility</dt><dd>{{ round(s.visibilitySm) }} SM</dd></div> }
      @for (layer of clouds(); track $index) {
        <div><dt>{{ $first ? 'Clouds' : '' }}</dt><dd>{{ layer.cover }} {{ thousands(layer.baseFtMsl) }} ft MSL</dd></div>
      } @empty {
        @if (s.cloudCover1 !== undefined && s.cloudCover1 !== null) { <div><dt>Clouds</dt><dd>None</dd></div> }
      }
      @if (s.rain) { <div><dt>Rain</dt><dd>{{ round(s.rain * 100) }}%</dd></div> }
    </dl>
  `,
})
export class ReplayWeather {
  readonly sample = input.required<ReplaySample>();

  protected readonly color = WIND_COLOR;
  protected readonly wind = computed(() => windFrom(this.sample().windVectorXMs, this.sample().windVectorZMs));
  protected readonly components = computed(() => {
    const wind = this.wind();
    const heading = this.sample().headingDegTrue;
    return wind && wind.kt && heading !== undefined && heading !== null ? windComponents(wind, heading) : null;
  });
  /** Under 50 fpm is left out. */
  protected readonly verticalAir = computed(() => {
    const up = this.sample().windUpMs;
    const fpm = up === undefined || up === null ? 0 : verticalAirFpm(up);
    return Math.abs(fpm) >= 50 ? fpm : null;
  });
  protected readonly clouds = computed(() => {
    const s = this.sample();
    return cloudLayers([
      { cover: s.cloudCover1, baseFtMsl: s.cloudBase1FtMsl },
      { cover: s.cloudCover2, baseFtMsl: s.cloudBase2FtMsl },
      { cover: s.cloudCover3, baseFtMsl: s.cloudBase3FtMsl },
    ]);
  });

  protected readonly round = Math.round;
  protected readonly abs = Math.abs;
  protected pad(degrees: number): string {
    return String(degrees).padStart(3, '0');
  }
  protected inHg(hpa: number): string {
    return inchesOfMercury(hpa).toFixed(2);
  }
  protected thousands(feet: number): string {
    return (Math.round(feet / 100) * 100).toLocaleString('en-US');
  }
}
