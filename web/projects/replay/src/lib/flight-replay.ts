import { Component, DestroyRef, ElementRef, OnInit, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { minutesSeconds } from './clock';
import { indexAt } from './flight-path';
import { FORCE_COLORS, ForceReadout, SMALL_FORCE_SCALE } from './force-arrows';
import { ReplayScene, ReplayView } from './replay-scene';
import { ReplayWeather } from './replay-weather';
import { ELEVATION_CREDIT_URL, ElevationSource, ElevationTiles } from './elevation-tiles';
import { Imagery, ImagerySource, preloadTerrain } from './map-ground';
import { PassingPreferences, ReplayPreferences, ReplaySources } from './replay-host';
import { ReplaySample, ReplaySpan } from './replay-sample';
import { SURFACE_COLOR } from './surface-arrows';

const SPEEDS = [0.5, 1, 2, 4];
const LBF_PER_N = 0.224809;
const FULL_FLAPS_DEG = 30;

/** Kept per imagery: the street map half faded over the plain ground, the photographs at full strength. */
const MAP_OPACITY: Record<Imagery, { key: string; fallback: number }> = {
  streets: { key: 'replay.mapOpacity', fallback: 50 },
  satellite: { key: 'replay.mapOpacity.satellite', fallback: 100 },
};
const TERRAIN = 'replay.terrain';
const IMAGERY = 'replay.imagery';
/** The longest wait for the terrain around the start, so a slow or missing connection never holds the replay up. */
const TERRAIN_WAIT_MS = 3000;
const FORCES = 'replay.forces';
const FORCE_PARTS = 'replay.forceParts';
const SURFACES = 'replay.surfaces';
const SURFACE_FORCES = 'replay.surfaceForces';
const WEATHER = 'replay.weather';

const NO_POSITIONS = 'This recording has no position data to replay.';
const COULD_NOT_START = 'The 3D replay could not start in this browser.';
const COULD_NOT_LOAD = 'The flight could not be loaded for the replay. Reload the page to try again.';

/**
 * Holds the playback (where in the flight, how fast, what is switched on); the picture is drawn by ReplayScene.
 * It fetches only what its `sources` name and the public map and terrain tiles.
 */
@Component({
  selector: 'app-flight-replay',
  imports: [ReplayWeather],
  styleUrl: './flight-replay.scss',
  template: `
    <section #replay class="debrief replay" [class.fullscreen]="fullscreen()">
      <header><h2>Replay</h2>
        <div class="seg" role="group" aria-label="Camera">
          @for (v of views; track v.id) {
            <button type="button" [class.on]="view() === v.id" [attr.aria-pressed]="view() === v.id" (click)="setView(v.id)">{{ v.label }}</button>
          }
        </div>
        @if (canFullscreen) {
          <button type="button" class="ghost fullscreen-toggle" (click)="toggleFullscreen()">{{ fullscreen() ? 'Exit full screen' : 'Full screen' }}</button>
        }
      </header>

      @if (error(); as e) { <p class="muted">{{ e }}</p> }

      <div class="replay-stage">
        <div class="replay-picture">
          <div #host class="replay-canvas"></div>
          @if (current(); as s) {
            <dl class="replay-hud mono">
              <div><dt>IAS</dt><dd>{{ n(s.airspeedKt) }} kts</dd></div>
              <div><dt>ALT</dt><dd>{{ n(s.altitudeFtMsl) }} ft</dd></div>
              <div><dt>Above rwy</dt><dd>{{ n(s.heightAboveRunwayFt ?? s.heightFtAgl) }} ft</dd></div>
              <div><dt>VS</dt><dd>{{ n(s.verticalSpeedFpm) }} fpm</dd></div>
              <div><dt>Pitch</dt><dd>{{ n(s.pitchDeg, 1) }}°</dd></div>
              <div><dt>Bank</dt><dd>{{ n(s.bankDeg, 1) }}°</dd></div>
              <div><dt>Heading</dt><dd>{{ n(s.headingDegTrue) }}°</dd></div>
              <div><dt>RPM</dt><dd>{{ n(s.engineRpm) }}</dd></div>
              <div><dt>Throttle</dt><dd>{{ pct(s.throttleRatio) }}</dd></div>
              <div><dt>Flaps</dt><dd>{{ flaps(s.flapRatio) }}</dd></div>
              <div><dt>Ball</dt><dd>{{ n(s.slipDeg, 1) }}°</dd></div>
              <div><dt>G</dt><dd>{{ n(s.loadFactorG, 2) }}</dd></div>
              @if (s.centerlineOffsetM !== undefined && s.centerlineOffsetM !== null && abs(s.centerlineOffsetM) < 3000) {
                <div><dt>Centerline</dt><dd>{{ n(abs(s.centerlineOffsetM)) }} m {{ s.centerlineOffsetM >= 0 ? 'R' : 'L' }}</dd></div>
                <div><dt>Runway</dt><dd>{{ s.runwayName }}</dd></div>
              }
              @if (s.glidepathDeg !== undefined && s.glidepathDeg !== null && s.glidepathDeg < 15) { <div><dt>Glidepath</dt><dd>{{ n(s.glidepathDeg, 1) }}°</dd></div> }
            </dl>
          }
          @if (mapOpacity() > 0 || terrain()) {
            <span class="replay-credit">
              @if (mapOpacity() > 0 && imagerySources().has('usgs')) { Imagery: USDA, USGS The National Map · }
              @if (mapOpacity() > 0) { <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener">© OpenStreetMap contributors</a> }
              @if (terrain() && elevationSources().has('sim')) { · Elevation: {{ sources().terrain?.credit }} }
              @if (terrain() && elevationSources().has('online')) { · <a [href]="elevationCredit" target="_blank" rel="noopener">Elevation: Tilezen, SRTM, USGS, and others</a> }
            </span>
          }
        </div>
        @if (showForces() && forceReadout(); as f) {
          <dl class="replay-forces mono">
            <div><dt><i [style.background]="colors.lift"></i>Lift</dt><dd>{{ lbf(f.lift) }}</dd></div>
            <div><dt><i [style.background]="colors.weight"></i>Weight</dt><dd>{{ lbf(f.weight) }}</dd></div>
            <div><dt><i [style.background]="colors.thrust"></i>Thrust</dt><dd>{{ lbf(f.thrust) }}</dd></div>
            <div><dt><i [style.background]="colors.drag"></i>Drag</dt><dd>{{ lbf(f.drag) }}</dd></div>
            <div><dt><i [style.background]="colors.side"></i>Side force</dt><dd>{{ sideways(f.side) }}</dd></div>
            <div class="sep"><dt>Lift, vertical</dt><dd>{{ lbf(f.liftVertical) }}</dd></div>
            <div><dt>Lift, horizontal</dt><dd>{{ lbf(f.liftHorizontal) }}</dd></div>
            <div class="sep"><dt>Up minus down</dt><dd>{{ signed(f.netVertical) }}</dd></div>
            @if (f.netAlong !== undefined) { <div><dt>Thrust minus drag</dt><dd>{{ signed(f.netAlong) }}</dd></div> }
            <div class="note"><dd>Thrust, drag, and side force drawn {{ smallScale }}× longer</dd></div>
          </dl>
        }
        @if (showForces() && !hasForces() && samples().length) {
          <p class="replay-forces note">This recording was made before forces were recorded. Fly it again to see them.</p>
        }
        @if (current(); as s) {
          <div class="replay-lower">
            @if (showWeather()) {
              @if (hasWeather()) { <app-replay-weather [sample]="s" /> }
              @else { <p class="replay-missing">This recording was made before the weather was recorded. Fly it again to see it.</p> }
            }
            @if (showSurfaces()) {
              <dl class="replay-surfaces mono">
                <div><dt><i [style.background]="surfaceColor"></i>Elevator</dt><dd>{{ deflection(s.elevatorDeg, 'down', 'up') }}</dd></div>
                <div><dt>Ailerons</dt><dd>{{ deflection(s.aileronDeg, 'right roll', 'left roll') }}</dd></div>
                <div><dt>Rudder</dt><dd>{{ deflection(s.rudderDeg, 'left', 'right') }}</dd></div>
                <div class="note"><dd>{{ surfaceForces() ? 'Arrows: the force each makes' : 'Arrows: the way each moved' }}</dd></div>
              </dl>
            }
          </div>
        }
      </div>

      <div class="replay-controls">
        <button type="button" class="ghost play" (click)="togglePlay()" [attr.aria-label]="playing() ? 'Pause' : 'Play'">{{ playing() ? 'Pause' : 'Play' }}</button>
        <div class="timeline">
          @for (b of bands(); track b.left) { <span class="band-mark" [style.left.%]="b.left" [style.width.%]="b.width"></span> }
          @for (b of repeatBands(); track b.left) { <span class="band-mark repeat" [style.left.%]="b.left" [style.width.%]="b.width"></span> }
          @for (left of tryLines(); track left) { <span class="try-line" [style.left.%]="left"></span> }
          <input type="range" aria-label="Replay position" min="0" [max]="duration()" step="0.1" [value]="time()" (input)="scrub($event)" />
        </div>
        <span class="mono small clock">{{ clock(time()) }} / {{ clock(duration()) }}</span>
        <div class="seg" role="group" aria-label="Playback speed">
          @for (s of speeds; track s) {
            <button type="button" [class.on]="speed() === s" (click)="speed.set(s)">{{ s }}×</button>
          }
        </div>
        <label class="toggle small"><input type="checkbox" [checked]="showForces()" (change)="toggleForces()" /> Forces</label>
        <label class="toggle small"><input type="checkbox" [checked]="showComponents()" [disabled]="!showForces()" (change)="toggleComponents()" /> Vertical and horizontal parts</label>
        <label class="toggle small"><input type="checkbox" [checked]="showSurfaces()" (change)="toggleSurfaces()" /> Control surface deflection</label>
        <label class="toggle small"><input type="checkbox" [checked]="surfaceForces()" [disabled]="!showSurfaces()" (change)="toggleSurfaceForces()" /> As the force they make</label>
        <label class="toggle small"><input type="checkbox" [checked]="showWeather()" (change)="toggleWeather()" /> Weather</label>
        <label class="toggle small"><input type="checkbox" [checked]="terrain()" (change)="toggleTerrain()" /> Terrain</label>
        <div class="seg" role="group" aria-label="Map">
          @for (m of imageries; track m.id) {
            <button type="button" [class.on]="imagery() === m.id" [attr.aria-pressed]="imagery() === m.id" (click)="setImagery(m.id)">{{ m.label }}</button>
          }
        </div>
        <label class="map-opacity small">Map
          <input type="range" min="0" max="100" step="5" [value]="mapOpacity()" (input)="setMapOpacity($event)" />
          <span class="mono">{{ mapOpacity() }}%</span>
        </label>
      </div>
      <p class="muted small">Drag the timeline to move through the flight. Shaded parts are where the graded tasks happened. @if (tryLines().length) { Lines mark where you started another try. } @if (repeatBands().length) { Amber parts may be repeats of the maneuver. } Forces shows lift, weight, thrust, and drag acting on the aircraft, with the vertical and horizontal part of each if you want them: in a bank, the vertical part of lift falls below weight unless you add back pressure. The purple side force is the air pushing the aircraft sideways when it isn't flying straight into the relative wind, in a slip or a skid; with the ball centered it is close to nothing. Control surface deflection puts an arrow on the trailing edge of the elevator, each aileron, and the rudder, pointing the way it moved and longer the further it moved, since a few degrees hardly show on the model. As the force they make turns each arrow around to show the push the deflection makes on its surface: a trailing edge that goes down lifts that surface up, so the elevator up pushes the tail down and the right rudder pushes the tail left. Weather draws the wind as a blue arrow coming at the aircraft from upwind, longer the stronger it blows, and lists the wind (true, as in a METAR), the headwind and crosswind on the nose, temperature, altimeter, visibility, and clouds. In Chase and Free, drag to look around and scroll to zoom. Double-click resets Chase. Ailerons, Elevator, and Rudder are close-ups of those surfaces as they moved. Satellite shows aerial photographs over the United States (from the US government's National Map) and the street map elsewhere. Terrain raises the map on the real hills and mountains: the sim's own, saved while you fly, or public elevation data where the sim's isn't saved; off, the ground is a flat map. The map and the terrain need an internet connection.</p>
    </section>
  `,
})
export class FlightReplay implements OnInit {
  /**
   * In the order flown; null while the host is still getting it. One replay shows one flight:
   * it starts with the first samples it is given and does not start again for others.
   */
  readonly flight = input<ReplaySample[] | null>(null);
  /** The host could not get the flight. */
  readonly unavailable = input(false);
  /** Stretches shaded on the timeline (in the school: where the graded tasks happened). */
  readonly tasks = input<ReplaySpan[]>([]);
  /** Moments marked with a line on the timeline (in the school: where the student started another try). */
  readonly tryStarts = input<number[]>([]);
  /** Stretches shaded in amber (in the school: what may be a repeat of the maneuver). */
  readonly repeats = input<{ startS: number; endS: number }[]>([]);
  readonly sources = input<ReplaySources>({});
  /** Without one, choices last as long as the page. */
  readonly preferences = input<ReplayPreferences>(new PassingPreferences());

  private readonly destroyRef = inject(DestroyRef);
  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host');
  private readonly replay = viewChild.required<ElementRef<HTMLElement>>('replay');

  protected readonly views: { id: ReplayView; label: string }[] = [
    { id: 'chase', label: 'Chase' },
    { id: 'cockpit', label: 'Cockpit' },
    { id: 'free', label: 'Free' },
    { id: 'ailerons', label: 'Ailerons' },
    { id: 'elevator', label: 'Elevator' },
    { id: 'rudder', label: 'Rudder' },
  ];
  protected readonly speeds = SPEEDS;
  protected readonly view = signal<ReplayView>('chase');
  protected readonly speed = signal(1);
  /** The choices below stand at their defaults until `ngOnInit` reads the kept ones, before anything is drawn. */
  protected readonly mapOpacity = signal(MAP_OPACITY.satellite.fallback);
  protected readonly playing = signal(false);
  protected readonly time = signal(0);
  private readonly problem = signal<string | null>(null);
  protected readonly error = computed(() => this.problem() ?? (this.unavailable() ? COULD_NOT_LOAD : null));
  /** The first samples given. */
  protected readonly samples = signal<ReplaySample[]>([]);

  protected readonly duration = computed(() => {
    const s = this.samples();
    return s.length ? s[s.length - 1].simTimeS - s[0].simTimeS : 0;
  });

  protected readonly bands = computed(() => {
    const s = this.samples();
    const d = this.duration();
    if (!s.length || !d) return [];
    return this.tasks()
      .filter((t) => t.startS !== undefined && t.endS !== undefined)
      .map((t) => ({ left: ((t.startS! - s[0].simTimeS) / d) * 100, width: ((t.endS! - t.startS!) / d) * 100 }));
  });

  protected readonly repeatBands = computed(() => {
    const s = this.samples();
    const d = this.duration();
    if (!s.length || !d) return [];
    return this.repeats().map((r) => ({ left: ((r.startS - s[0].simTimeS) / d) * 100, width: ((r.endS - r.startS) / d) * 100 }));
  });

  protected readonly tryLines = computed(() => {
    const s = this.samples();
    const d = this.duration();
    return s.length && d ? this.tryStarts().map((t) => ((t - s[0].simTimeS) / d) * 100) : [];
  });

  protected readonly current = computed(() => this.sampleAt(this.time()));
  protected readonly showForces = signal(true);
  protected readonly showComponents = signal(true);
  protected readonly showSurfaces = signal(true);
  protected readonly surfaceForces = signal(true);
  protected readonly showWeather = signal(true);
  protected readonly terrain = signal(true);
  protected readonly imageries: { id: Imagery; label: string }[] = [
    { id: 'streets', label: 'Streets' },
    { id: 'satellite', label: 'Satellite' },
  ];
  protected readonly imagery = signal<Imagery>('satellite');
  /** For the credit. */
  protected readonly imagerySources = signal<ReadonlySet<ImagerySource>>(new Set());
  protected readonly elevationCredit = ELEVATION_CREDIT_URL;
  /** For the credit: the host's own terrain, the online tiles, or both. */
  protected readonly elevationSources = signal<ReadonlySet<ElevationSource>>(new Set());
  /** Shared with the map, so heights fetched while the replay loads are already there. */
  private elevation!: ElevationTiles;
  protected readonly hasWeather = computed(() => this.samples().some((s) => s.windVectorXMs !== undefined && s.windVectorXMs !== null));
  protected readonly surfaceColor = SURFACE_COLOR;
  protected readonly hasForces = computed(() => this.samples().some((s) => s.liftN !== undefined && s.liftN !== null));
  protected readonly forceReadout = signal<ForceReadout | null>(null);
  protected readonly colors = FORCE_COLORS;
  protected readonly smallScale = SMALL_FORCE_SCALE;
  private scene?: ReplayScene;
  private started = false;
  private frame = 0;
  private destroyed = false;
  private lastTick = 0;

  /** Not on an iPhone, where the browser doesn't allow it. */
  protected readonly canFullscreen = typeof document !== 'undefined' && document.fullscreenEnabled;
  protected readonly fullscreen = signal(false);

  constructor() {
    // The replay starts once its own page is drawn and the flight is there, whichever comes last.
    const rendered = signal(false);
    afterNextRender(() => rendered.set(true));
    effect(() => {
      const flight = this.flight();
      if (!rendered() || !flight || this.started) return;
      this.started = true;
      untracked(() => void this.init(flight));
    });
    // Escape or the browser's own control also leaves full screen; this keeps the button's label true.
    const fullscreenChanged = () => this.fullscreen.set(document.fullscreenElement === this.replay().nativeElement);
    document.addEventListener('fullscreenchange', fullscreenChanged);
    this.destroyRef.onDestroy(() => {
      this.destroyed = true;
      document.removeEventListener('fullscreenchange', fullscreenChanged);
      cancelAnimationFrame(this.frame);
      this.scene?.dispose();
    });
  }

  /** Inputs are first readable here. */
  ngOnInit(): void {
    const kept = this.preferences();
    this.showForces.set(kept.flag(FORCES, true));
    this.showComponents.set(kept.flag(FORCE_PARTS, true));
    this.showSurfaces.set(kept.flag(SURFACES, true));
    this.surfaceForces.set(kept.flag(SURFACE_FORCES, true));
    this.showWeather.set(kept.flag(WEATHER, true));
    this.terrain.set(kept.flag(TERRAIN, true));
    this.imagery.set(this.savedImagery());
    this.mapOpacity.set(this.opacityFor(this.imagery()));
    this.elevation = new ElevationTiles((source) => {
      if (!this.elevationSources().has(source)) this.elevationSources.set(new Set([...this.elevationSources(), source]));
    }, this.sources().terrain);
  }

  private get settings(): ReplayPreferences {
    return this.preferences();
  }

  protected toggleFullscreen(): void {
    if (document.fullscreenElement) void document.exitFullscreen();
    else void this.replay().nativeElement.requestFullscreen().catch(() => undefined);
  }

  private async init(samples: ReplaySample[]): Promise<void> {
    try {
      if (samples.length < 2) {
        this.problem.set(NO_POSITIONS);
        return;
      }
      this.samples.set(samples);
      // The terrain around the start is fetched while the 3D library loads, so the replay opens with the hills already in place.
      const terrainReady = this.terrain()
        ? Promise.race([preloadTerrain(this.elevation, samples[0].latitudeDeg, samples[0].longitudeDeg, startHeightM(samples[0])), new Promise((done) => setTimeout(done, TERRAIN_WAIT_MS))])
        : Promise.resolve();
      // The 3D library is large, so it is loaded only when there is a flight to show.
      const [three, orbit, gltf, line2, lineGeometry, lineMaterial] = await Promise.all([
        import('three'),
        import('three/examples/jsm/controls/OrbitControls.js'),
        import('three/examples/jsm/loaders/GLTFLoader.js'),
        import('three/examples/jsm/lines/Line2.js'),
        import('three/examples/jsm/lines/LineGeometry.js'),
        import('three/examples/jsm/lines/LineMaterial.js'),
        terrainReady,
      ]);
      // Destroyed while the library loaded: a scene made now would never be disposed.
      if (this.destroyed) return;
      const fat = { Line2: line2.Line2, LineGeometry: lineGeometry.LineGeometry, LineMaterial: lineMaterial.LineMaterial };
      this.scene = new ReplayScene(three, orbit.OrbitControls, gltf.GLTFLoader, this.sources().aircraftModel, fat, this.host().nativeElement, samples, this.mapOpacity() / 100, this.terrain(), this.elevation, this.imagery(), (source) => {
        if (!this.imagerySources().has(source)) this.imagerySources.set(new Set([...this.imagerySources(), source]));
      });
      this.frame = requestAnimationFrame((t) => this.loop(t));
    } catch {
      this.problem.set(COULD_NOT_START);
    }
  }

  /** Takes a moment on the samples' clock. */
  seekTo(simS: number): void {
    const s = this.samples();
    if (!s.length) return;
    this.time.set(Math.min(this.duration(), Math.max(0, simS - s[0].simTimeS)));
    this.requestDraw();
  }

  private sampleAt(time: number): ReplaySample | null {
    const s = this.samples();
    return s.length ? s[indexAt(s, time)] : null;
  }

  /** Draws only when the moment or the picture has changed. */
  private loop(now: number): void {
    const scene = this.scene!;
    const dt = this.lastTick ? (now - this.lastTick) / 1000 : 0;
    this.lastTick = now;
    if (this.playing()) {
      const next = Math.min(this.duration(), this.time() + dt * this.speed());
      this.time.set(next);
      if (next >= this.duration()) this.playing.set(false);
      scene.dirty = true;
    }
    if (scene.dirty) this.forceReadout.set(scene.draw(this.time(), {
        forces: this.showForces(),
        forceParts: this.showComponents(),
        surfaces: this.showSurfaces(),
        surfaceForces: this.surfaceForces(),
        wind: this.showWeather(),
      }));
    this.frame = requestAnimationFrame((t) => this.loop(t));
  }

  private requestDraw(): void {
    if (this.scene) this.scene.dirty = true;
  }

  protected setView(view: ReplayView): void {
    this.view.set(view);
    this.scene?.setView(view);
  }

  protected togglePlay(): void {
    if (!this.playing() && this.time() >= this.duration()) this.time.set(0);
    this.lastTick = 0;
    this.playing.set(!this.playing());
  }

  protected scrub(event: Event): void {
    this.time.set(Number((event.target as HTMLInputElement).value));
    this.requestDraw();
  }

  protected setMapOpacity(event: Event): void {
    const value = Number((event.target as HTMLInputElement).value);
    this.mapOpacity.set(value);
    this.scene?.setMapOpacity(value / 100);
    this.settings.save(MAP_OPACITY[this.imagery()].key, value);
  }

  private savedImagery(): Imagery {
    // Satellite unless the street map was chosen on this device.
    return this.settings.text(IMAGERY) === 'streets' ? 'streets' : 'satellite';
  }

  private opacityFor(imagery: Imagery): number {
    return this.settings.number(MAP_OPACITY[imagery].key, MAP_OPACITY[imagery].fallback, 0, 100);
  }

  protected toggleForces(): void {
    this.showForces.set(!this.showForces());
    this.settings.save(FORCES, this.showForces());
    this.requestDraw();
  }

  protected toggleComponents(): void {
    this.showComponents.set(!this.showComponents());
    this.settings.save(FORCE_PARTS, this.showComponents());
    this.requestDraw();
  }

  protected toggleSurfaces(): void {
    this.showSurfaces.set(!this.showSurfaces());
    this.settings.save(SURFACES, this.showSurfaces());
    this.requestDraw();
  }

  protected setImagery(imagery: Imagery): void {
    this.imagery.set(imagery);
    this.settings.save(IMAGERY, imagery);
    this.imagerySources.set(new Set());
    this.mapOpacity.set(this.opacityFor(imagery));
    this.scene?.setMapOpacity(this.mapOpacity() / 100);
    this.scene?.setImagery(imagery);
  }

  protected toggleTerrain(): void {
    this.terrain.set(!this.terrain());
    this.settings.save(TERRAIN, this.terrain());
    this.scene?.setTerrain(this.terrain());
  }

  protected toggleWeather(): void {
    this.showWeather.set(!this.showWeather());
    this.settings.save(WEATHER, this.showWeather());
    this.requestDraw();
  }

  protected toggleSurfaceForces(): void {
    this.surfaceForces.set(!this.surfaceForces());
    this.settings.save(SURFACE_FORCES, this.surfaceForces());
    this.requestDraw();
  }

  /** Positive is trailing edge down (the rudder's: left). */
  protected deflection(deg: number | null | undefined, positive: string, negative: string): string {
    if (deg === null || deg === undefined) return '–';
    const rounded = Math.round(Math.abs(deg));
    return rounded === 0 ? '0°' : `${rounded}° ${deg > 0 ? positive : negative}`;
  }

  /** Forces in pounds, as the POH and FAA handbooks give them. */
  protected lbf(newtons: number | undefined): string {
    return newtons === undefined ? '–' : `${Math.round(newtons * LBF_PER_N).toLocaleString('en-US')} lbf`;
  }

  /** Positive is to the right. */
  protected sideways(newtons: number | undefined): string {
    if (newtons === undefined) return '–';
    const value = Math.round(Math.abs(newtons) * LBF_PER_N);
    return value === 0 ? '0 lbf' : `${value.toLocaleString('en-US')} lbf ${newtons > 0 ? 'R' : 'L'}`;
  }

  protected signed(newtons: number): string {
    const value = Math.round(newtons * LBF_PER_N);
    return `${value > 0 ? '+' : value < 0 ? '−' : ''}${Math.abs(value).toLocaleString('en-US')} lbf`;
  }

  protected n(value: number | null | undefined, digits = 0): string {
    return value === null || value === undefined ? '–' : value.toFixed(digits);
  }

  protected pct(value: number | null | undefined): string {
    return value === null || value === undefined ? '–' : `${Math.round(value * 100)}%`;
  }

  protected flaps(value: number | null | undefined): string {
    return value === null || value === undefined ? '–' : `${Math.round(value * FULL_FLAPS_DEG)}°`;
  }

  protected abs = Math.abs;

  protected readonly clock = minutesSeconds;
}

/** Decides how fine the opening view's map is. */
function startHeightM(first: ReplaySample): number {
  return (first.heightAboveRunwayFt ?? first.heightFtAgl ?? 0) * 0.3048;
}
