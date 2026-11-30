// What the test pilot does in each exercise flown by landings.mjs. Lateral: hold the runway heading, corrected toward the centerline.
const track = (c, gain = 0.12, max = 12) => c.rwy - c.clamp((c.live.centerlineOffsetM ?? 0) * gain, -max, max);
/** The school's own runway geometry, read from the running recording once a second: along the runway and height above it. */
async function geo(c) {
  if (!c.live.attempt?.id || (c.geoT && c.t - c.geoT < 1)) return;
  c.geoT = c.t;
  try {
    const last = async (f) => { const a = await (await fetch(`${B}/api/attempts/${c.live.attempt.id}/series?field=${f}`)).json(); return a.at(-1)?.v; };
    c.along = await last('runwayAlongM'); c.hRwy = await last('heightAboveRunwayFt');
  } catch { /* keep the last */ }
}
/** Vertical speed to hold the 3° path aimed 300 m past the threshold. */
const pathVs = (c) => {
  const base = -5.3 * c.pilot.S.gs * 1.944;
  if (c.along == null || c.hRwy == null) return Math.round(base);
  const want = Math.max(0, (300 - c.along) * 0.0524 * 3.281);
  return Math.round(c.clamp(base + 4 * (want - c.hRwy), base - 350, base + 350));
};
const steerAir = (c) => { if (!c.pilot.S.gnd && c.pilot.T.lat === 'hdg') c.pilot.aim({ hdg: track(c) }); };

/** A stable approach on a 3° path: about five times the ground speed in ft/min, corrected for height against the path. */
const approach = (c, speed) => {
  c.pilot.aim({ lat: 'hdg', vert: 'vs', vs: -Math.round(5.1 * c.pilot.S.gs * 1.944), thrMode: 'auto', speed, flap: 1, lowOk: false, protect: true, ground: true });
};

/** An approach-corrections part: the path held with the vertical speed and the airspeed with the power, each error made when its prompt asks; then a climb away. */
function corrections(part, onPrompt) {
  return {
    exercise: 'approach-corrections', part, airborne: true, linger: 3, grade: true,
    async begin(c) { approach(c, 70); c.vsBias = 0; c.clTarget = 0; },
    onPrompt,
    async tick(c) {
      const P = c.pilot;
      await geo(c);
      if (!c.climbing) {
        P.aim({ vs: pathVs(c) + c.vsBias, hdg: c.rwy - c.clamp(((c.live.centerlineOffsetM ?? 0) - c.clTarget) * 0.15, -10, 10) });
        if (P.aglFt() < 350 || c.live.attempt?.done) { c.climbing = true; c.log('CLIMB AWAY at', P.aglFt().toFixed(0), 'ft'); P.aim({ vert: 'ias', speed: 75, thrMode: 'fixed', thr: 1, flap: 0.33, hdg: c.rwy }); }
      }
    },
  };
}

let B = 'http://localhost:4311';
export default (base) => { B = base; return ({
  takeoff: {
    exercise: 'takeoff', airborne: false, linger: 10,
    async begin(c) {
      await c.set('sim/cockpit2/controls/parking_brake_ratio', 0);
      c.pilot.aim({ ground: true, lat: 'hdg', hdg: c.rwy, vert: 'pitch', theta: 0, thrMode: 'fixed', thr: 1, flap: 0, protect: false, lowOk: true, pedal: 0.1, rud: 'coord' });
    },
    tick(c) {
      const P = c.pilot, S = P.S;
      if (S.gnd) {
        P.aim({ pedal: c.clamp(0.12 - 0.03 * (c.live.centerlineOffsetM ?? 0) - 0.1 * c.norm(S.psi - c.rwy), -0.8, 0.8) });
        if (S.ias >= 55) P.aim({ theta: 8 });
      } else {
        if (P.T.vert === 'pitch' && S.ias > 60) P.aim({ vert: 'ias', speed: 75 });
        if (P.T.vert === 'pitch') P.aim({ theta: 5 });
        steerAir(c);
      }
    },
    after(c) { c.pilot.aim({ vert: 'alt', alt: c.pilot.alt(), thrMode: 'auto', speed: 90 }); },
  },

  /** The whole landing: the approach, a flare with the power taken off over about three seconds, the touchdown, the nosewheel, then the brakes. */
  landing: {
    exercise: 'landing', airborne: false, linger: 4, grade: true,
    async begin(c) { approach(c, 70); c.phase = 'final'; },
    onPrompt(c, p) { if (p.startsWith('Short final')) c.pilot.aim({ speed: 61 }); },
    async tick(c) {
      const P = c.pilot, S = P.S, agl = P.aglFt();
      if (c.phase === 'final') {
        steerAir(c);
        if (agl < 400 && !P.T.lowOk && Math.abs(S.ph) < 15 && S.vs > -900) { P.aim({ lowOk: true, protect: false }); c.log('low flying allowed at', agl.toFixed(0), 'ft'); } P.aim({ vs: -Math.round(5.1 * S.gs * 1.944) });
        if (agl < 20 && c.t > 30) { c.phase = 'flare'; c.thr = P.thrOut; c.log('FLARE at', agl.toFixed(0), 'ft, throttle', c.thr.toFixed(2)); P.aim({ vs: -150, thrMode: 'fixed', thr: c.thr }); }
      } else if (c.phase === 'flare') {
        steerAir(c);
        c.thr = Math.max(0, c.thr - 0.03); P.aim({ thr: c.thr, vs: agl < 6 ? -80 : -150 });
        if (S.gnd) { c.phase = 'mains'; c.tdT = c.t; c.log('TOUCHDOWN ias', S.ias.toFixed(0), 'g', S.g?.toFixed(2)); P.aim({ vert: 'pitch', theta: Math.max(S.th, 4), thr: 0 }); }
      } else if (c.phase === 'mains') {
        P.aim({ pedal: c.clamp(-0.03 * (c.live.centerlineOffsetM ?? 0) - 0.1 * c.norm(S.psi - c.rwy), -0.8, 0.8), theta: c.t - c.tdT > 2 ? -3 : P.T.theta });
        const nose = (await c.get('sim/flightmodel2/gear/on_ground'))[0];
        if (nose) { c.phase = 'roll'; c.log('NOSEWHEEL down at', S.ias.toFixed(0), 'kts'); }
      } else if (c.phase === 'roll') {
        P.aim({ pedal: c.clamp(-0.03 * (c.live.centerlineOffsetM ?? 0) - 0.1 * c.norm(S.psi - c.rwy), -0.8, 0.8), theta: -3 });
        await c.set('sim/cockpit2/controls/left_brake_ratio', 0.5); await c.set('sim/cockpit2/controls/right_brake_ratio', 0.5);
      }
    },
    async finish(c) {
      await c.set('sim/cockpit2/controls/left_brake_ratio', 0); await c.set('sim/cockpit2/controls/right_brake_ratio', 0);
      await c.set('sim/cockpit2/controls/parking_brake_ratio', 1); await c.set('sim/cockpit2/engine/actuators/throttle_ratio_all', 0);
    },
  },
  /** Down into the flare over the runway, then the go-around from there, each action when its prompt calls for it. */
  'ga-low': {
    exercise: 'go-around', part: 'Go-around from the flare, full flaps', airborne: true, linger: 4, grade: true,
    async begin(c) { approach(c, 65); c.phase = 'final'; },
    onPrompt(c, p) {
      const P = c.pilot;
      if (p.startsWith('Go around')) { c.phase = 'ga'; c.log('GO AROUND at', P.aglFt().toFixed(0), 'ft'); P.aim({ vert: 'ias', speed: 62, thrMode: 'fixed', thr: 1 }); }
      if (p.startsWith('Flaps twenty')) P.aim({ flap: 0.67 });
      if (p.startsWith('Passing sixty')) P.aim({ flap: 0.33 });
      if (p.startsWith('Climb at seventy')) P.aim({ speed: 75 });
      if (p.startsWith('Three hundred')) P.aim({ flap: 0 });
    },
    async tick(c) {
      const P = c.pilot, S = P.S, agl = P.aglFt();
      steerAir(c); await geo(c);
      if (c.phase === 'final') {
        if (agl < 400 && !P.T.lowOk) { P.aim({ lowOk: true, protect: false }); c.log('low flying allowed at', agl.toFixed(0)); }
        const over = c.along != null && c.along > 0;
        P.aim({ vs: over && c.hRwy < 30 ? c.clamp(3 * (12 - c.hRwy), -150, 100) : pathVs(c) });
        if (agl < 4 && !c.warned) { c.warned = true; c.log('TOO LOW, going around by the test pilot'); P.aim({ vert: 'ias', speed: 62, thrMode: 'fixed', thr: 1 }); c.phase = 'ga'; }
      }
      if (c.phase === 'ga' && agl > 400 && P.T.lowOk) P.aim({ lowOk: false, protect: true });
    },
  },
  /** Over the runway held a few feet up with power, then settled onto the main wheels, then the touch-and-go. */
  'touch-power': {
    exercise: 'flare', part: 'A touch with power', airborne: false, linger: 3, grade: true,
    async begin(c) { approach(c, 65); c.phase = 'final'; },
    onPrompt(c, p) {
      const P = c.pilot;
      if (p.startsWith('Hold it just off')) { c.settleAt = c.t + 5; }
      if (p === 'Flaps up.') P.aim({ flap: 0 });
      if (p === 'Full power.') P.aim({ thr: 1 });
    },
    async tick(c) {
      const P = c.pilot, S = P.S, agl = P.aglFt();
      await geo(c);
      if (!S.gnd) steerAir(c);
      if (c.phase === 'final') {
        if (agl < 400 && !P.T.lowOk) P.aim({ lowOk: true, protect: false });
        const over = c.along != null && c.along > 30;
        if (over && agl < 40) { c.phase = 'hold'; c.thr = P.thrOut; c.log('HOLD-OFF phase at', agl.toFixed(0), 'ft, along', c.along); P.aim({ thrMode: 'fixed', thr: Math.max(0.3, c.thr) }); }
        else P.aim({ vs: pathVs(c) });
      }
      if (c.phase === 'hold') P.aim({ vs: c.clamp(-(agl - 3) * 12, -300, 60), thr: S.ias > 56 ? Math.max(0.2, P.T.thr - 0.004) : Math.min(0.45, P.T.thr + 0.004) });
      if (c.phase === 'hold' && c.settleAt && c.t > c.settleAt) c.phase = 'settle';
      if (c.phase === 'hold' && S.gnd) { c.phase = 'settle'; }
      if (c.phase === 'settle') { P.aim({ vs: -70, thr: Math.max(0.17, P.T.thr - 0.003) }); if (S.gnd) { c.phase = 'ground'; c.log('TOUCH at', S.ias.toFixed(0), 'kts, g', S.g?.toFixed(2)); P.aim({ vert: 'pitch', theta: Math.max(S.th, 3) }); } }
      if (c.phase === 'ground') {
        P.aim({ pedal: c.clamp(-0.03 * (c.live.centerlineOffsetM ?? 0) - 0.1 * c.norm(S.psi - c.rwy) + (P.T.thr > 0.9 ? 0.12 : 0), -0.8, 0.8), theta: S.ias >= 55 && P.T.thr > 0.9 ? 8 : 0 });
        if (!S.gnd && S.ias > 54 && P.T.thr > 0.9) { c.phase = 'away'; P.aim({ vert: 'ias', speed: 70, flap: 0 }); }
      }
      if (c.phase === 'away') { if (P.T.vert === 'ias' && agl > 400) P.aim({ lowOk: false, protect: true, speed: 75 }); }
    },
  },
  'ac-path': corrections('High and low on the glidepath', (c, p) => {
    if (p.startsWith('Go above')) c.vsBias = 350;
    if (p.startsWith('Back to two white')) c.vsBias = 0;
    if (p.startsWith('High up only')) c.vsBias = -350;
  }),
  'ac-speed': corrections('Fast and slow on the glidepath', (c, p) => {
    if (p.startsWith('Let the airspeed build')) c.pilot.aim({ speed: 81 });
    if (p.startsWith('Correct: raise')) c.pilot.aim({ speed: 70 });
    if (p.startsWith('Now let it slow')) c.pilot.aim({ speed: 64 });
    if (p.startsWith('Correct: lower')) c.pilot.aim({ speed: 70 });
  }),
  'ac-centerline': corrections('Off the centerline and back', (c, p) => {
    if (p.startsWith('Drift left')) c.clTarget = -55;
    if (p.startsWith('Back to the centerline')) c.clTarget = 0;
    if (p.startsWith('Now drift right')) c.clTarget = 55;
  }),
  /** Final, 61 over the threshold, the flare with the power off over about three seconds, the touch, then the touch-and-go. */
  'flare-idle': {
    exercise: 'flare', part: 'The flare to idle', airborne: false, linger: 3, grade: true,
    async begin(c) { approach(c, 61); c.phase = 'final'; },
    onPrompt(c, p) {
      const P = c.pilot;
      if (p === 'Flaps up.') P.aim({ flap: 0 });
      if (p === 'Full power.') P.aim({ thr: 1 });
    },
    async tick(c) {
      const P = c.pilot, S = P.S, agl = P.aglFt();
      await geo(c);
      if (!S.gnd && c.phase !== 'ground') steerAir(c);
      if (c.phase === 'final') {
        if (agl < 400 && !P.T.lowOk) P.aim({ lowOk: true, protect: false });
        P.aim({ vs: pathVs(c) });
        if (agl < 18 && c.along > 0) { c.phase = 'flare'; c.thr = P.thrOut; c.log('FLARE at', agl.toFixed(0), 'ft, throttle', c.thr.toFixed(2)); P.aim({ vs: -150, thrMode: 'fixed', thr: c.thr }); }
      } else if (c.phase === 'flare') {
        c.thr = Math.max(0, c.thr - 0.03); P.aim({ thr: c.thr, vs: agl < 6 ? -80 : -150 });
        if (S.gnd) { c.phase = 'ground'; c.log('TOUCHDOWN', S.ias.toFixed(0), 'kts, g', S.g?.toFixed(2)); P.aim({ vert: 'pitch', theta: Math.max(S.th, 3), thr: 0 }); }
      } else if (c.phase === 'ground') {
        P.aim({ pedal: c.clamp(-0.03 * (c.live.centerlineOffsetM ?? 0) - 0.1 * c.norm(S.psi - c.rwy) + (P.T.thr > 0.9 ? 0.12 : 0), -0.8, 0.8), theta: S.ias >= 55 && P.T.thr > 0.9 ? 8 : 0 });
        if (!S.gnd && S.ias > 54 && P.T.thr > 0.9) { c.phase = 'away'; P.aim({ vert: 'ias', speed: 70, flap: 0 }); steerAir(c); }
      }
    },
  },
}); };
