// A pilot that flies to targets: bank or heading, altitude or vertical speed or pitch or airspeed, power, flaps, rudder.
// For testing the school's plumbing in the real sim. It overrides the pilot's controls while active and gives them back on stop().
// It only takes the controls in the air (or when told to with T.ground), and it is not a safe pilot: watch it.
import { id, set } from './xp.mjs';
import { appendFileSync } from 'node:fs';

const READS = {
  ias: 'sim/flightmodel/position/indicated_airspeed', th: 'sim/flightmodel/position/theta', ph: 'sim/flightmodel/position/phi',
  psi: 'sim/flightmodel/position/psi', mag: 'sim/flightmodel/position/mag_psi', vs: 'sim/flightmodel/position/vh_ind_fpm',
  agl: 'sim/flightmodel/position/y_agl', el: 'sim/flightmodel/position/elevation', gnd: 'sim/flightmodel/failures/onground_any',
  P: 'sim/flightmodel/position/P', Q: 'sim/flightmodel/position/Q', R: 'sim/flightmodel/position/R', t: 'sim/time/total_running_time_sec',
  beta: 'sim/flightmodel/position/beta', slip: 'sim/cockpit2/gauges/indicators/slip_deg', stall: 'sim/flightmodel/failures/stallwarning',
  rpm: 'sim/cockpit2/engine/indicators/engine_speed_rpm', gs: 'sim/flightmodel/position/groundspeed', g: 'sim/flightmodel/forces/g_nrml',
  lat: 'sim/flightmodel/position/latitude', lon: 'sim/flightmodel/position/longitude', vx: 'sim/flightmodel/position/local_vx', vz: 'sim/flightmodel/position/local_vz',
};
const WRITES = {
  y: 'sim/joystick/yoke_pitch_ratio', r: 'sim/joystick/yoke_roll_ratio', h: 'sim/joystick/yoke_heading_ratio',
  thr: 'sim/cockpit2/engine/actuators/throttle_ratio_all', trim: 'sim/cockpit2/controls/elevator_trim', flap: 'sim/cockpit2/controls/flap_ratio',
};
export const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
export const norm = (a) => ((a + 540) % 360) - 180;

export class Pilot {
  S = {};
  // Targets. Change them with aim(); read S for the aircraft's state.
  T = { lat: 'hdg', bank: 0, hdg: null, rate: 0, vert: 'alt', alt: null, vs: 0, theta: 0, speed: 100, thrMode: 'auto', thr: 0.6, rpm: 2000,
        rud: 'coord', pedal: 0, beta: 0, flap: 0, protect: true, ground: false, brake: null };
  active = false;
  #ws; #rid = {}; #names = {}; #wid = {}; #thuse; #req = 10; #lastT = null; #tick = 0; #log;
  I = 0; thS = 0; thSp = null; thrI = 0; trim = 0; bankCmd = 0; rateBank = null; rudI = 0; stallTh = null; thrOut = 0.6; rpmI = 0; thetaT = 0;

  constructor(logFile) { this.#log = logFile; }
  log(...a) { if (this.#log) appendFileSync(this.#log, a.join(' ') + '\n'); }
  alt() { return this.S.el * 3.28084; }
  aglFt() { return this.S.agl * 3.28084; }

  async start() {
    for (const [k, n] of Object.entries(READS)) { const d = await id(n); if (!d) throw new Error('missing ' + n); this.#rid[k] = d.id; this.#names[d.id] = k; }
    for (const [k, n] of Object.entries(WRITES)) this.#wid[k] = (await id(n)).id;
    this.#thuse = (await id('sim/flightmodel/engine/ENGN_thro_use')).id;
    // X-Plane sometimes refuses a WebSocket right after other requests, so the connection is tried a few times.
    for (let i = 0; i < 10 && !this.#ws; i++) {
      try { this.#ws = await new Promise((res, rej) => { const w = new WebSocket('ws://localhost:8086/api/v3'); w.onopen = () => res(w); w.onerror = () => rej(new Error('ws')); }); }
      catch { await new Promise((r) => setTimeout(r, 700)); }
    }
    if (!this.#ws) throw new Error('X-Plane refused the WebSocket connection.');
    const datarefs = Object.entries(this.#rid).map(([k, id]) => (k === 'rpm' ? { id, index: 0 } : { id }));
    this.#ws.send(JSON.stringify({ req_id: this.#req++, type: 'dataref_subscribe_values', params: { datarefs } }));
    this.#ws.onmessage = (e) => this.#onMessage(e);
    while (this.S.ias === undefined || this.S.t === undefined || this.S.el === undefined) await new Promise((r) => setTimeout(r, 100));
  }

  async stop() {
    this.stopped = true;
    await this.#release();
    this.#ws?.close();
  }

  async #take() {
    this.trim = await (async () => { const d = await id(WRITES.trim); return (await (await fetch(`http://localhost:8086/api/v3/datarefs/${d.id}/value`)).json()).data; })();
    await set('sim/operation/override/override_joystick', 1); await set('sim/operation/override/override_throttles', 1);
    this.active = true; this.reset(); this.log('TAKE controls');
  }
  async #release() {
    this.active = false;
    await set('sim/operation/override/override_joystick', 0); await set('sim/operation/override/override_throttles', 0);
    this.log('RELEASE controls');
  }

  /** Forget everything learned about the present flight condition: after a teleport, or when taking over. */
  reset() {
    const S = this.S;
    this.T.alt = this.alt(); this.T.hdg = S.psi; this.I = 0; this.thS = S.th - 3; this.thSp = null; this.thrI = 0; this.bankCmd = S.ph; this.rateBank = null; this.rudI = 0; this.stallTh = null;
  }

  // A target that is not a number is never taken: one NaN in a hold's integrator leaves the Pilot without that axis for the rest of the flight (it crashed the aircraft).
  aim(t) { for (const [k, v] of Object.entries(t)) if (typeof v !== 'number' || Number.isFinite(v)) this.T[k] = v; }

  #onMessage(e) {
    const m = JSON.parse(e.data);
    if (m.type !== 'dataref_update_values') return;
    for (const [k, v] of Object.entries(m.data)) { const n = this.#names[k.trim()]; if (n) this.S[n] = Array.isArray(v) ? v[0] : v; }
    const S = this.S;
    if (S.ias === undefined || S.th === undefined || S.t === undefined || S.el === undefined || S.agl === undefined || this.stopped) return;
    const dt = this.#lastT === null ? 0.1 : clamp(S.t - this.#lastT, 0, 0.5); this.#lastT = S.t;
    if (dt === 0) return; // Paused.
    const want = this.T.ground || (!S.gnd && this.aglFt() > 60);
    if (want && !this.active && !this.taking) { this.taking = true; this.#take().finally(() => (this.taking = false)); return; }
    if (!want && this.active && !this.taking) { this.taking = true; this.#release().finally(() => (this.taking = false)); return; }
    if (this.active) this.#step(dt);
  }

  /**
   * Where the aircraft is against a line over the ground (T.line: a point on it and its true direction, a runway's centerline):
   * S.xt meters right of it, S.xtd meters a second to the right, S.along meters past the point. For 'line' and 'slip', and for steering on the ground.
   */
  #onLine() {
    const S = this.S, L = this.T.line;
    if (!L || S.lat === undefined) return;
    const h = L.hdg * Math.PI / 180;
    const east = (S.lon - L.lon) * Math.cos(L.lat * Math.PI / 180) * 111320, north = (S.lat - L.lat) * 110540;
    // T.xtBias corrects a line taken from where the aircraft stood: its direction is only as good as the heading read there.
    S.xt = east * Math.cos(h) - north * Math.sin(h) + (this.T.xtBias ?? 0); S.along = east * Math.sin(h) + north * Math.cos(h);
    S.xtd = S.vx * Math.cos(h) + S.vz * Math.sin(h);
  }

  #step(dt) {
    const S = this.S, T = this.T, a = this.alt();
    this.#onLine();
    // Lateral.
    let phiT, r;
    // Along a line over the ground: bank against the distance from it and the drift across it, so a crosswind ends in a crab without further input.
    // 'slip' is the same with the nose held along the line by the rudder (rud 'align'): the bank that stops the drift is the wing held low.
    if ((T.lat === 'line' || T.lat === 'slip') && T.line) {
      const slip = T.lat === 'slip';
      this.lineI = clamp((this.lineI ?? 0) + (slip ? 0.06 : 0.01) * S.xt * dt, -8, 8);
      phiT = clamp(-((T.lineGain ?? 0.24) * S.xt + (T.lineRate ?? 1.9) * S.xtd + this.lineI), -(T.lineBank ?? (slip ? 14 : 20)), T.lineBank ?? (slip ? 14 : 20));
    }
    else if (T.lat === 'hdg') phiT = clamp(1.5 * norm(T.hdg - S.psi), -20, 20);
    else if (T.lat === 'rate') {
      if (this.rateBank === null) this.rateBank = clamp(T.rate * 5.2 * (S.ias / 100), -35, 35);
      this.rateBank = clamp(this.rateBank + 1.2 * (T.rate - S.R) * dt, -40, 40); phiT = this.rateBank;
    } else phiT = T.bank;
    if (T.lat !== 'rate') this.rateBank = null;
    this.bankCmd += clamp(phiT - this.bankCmd, -(T.rollRate ?? 8) * dt, (T.rollRate ?? 8) * dt);
    r = T.lat === 'free' ? 0 : clamp(0.03 * (this.bankCmd - S.ph) - 0.012 * S.P, -0.7, 0.7);
    if (T.lat === 'free') this.bankCmd = S.ph;

    // Vertical: every mode ends in a pitch attitude to hold.
    let thetaT = this.thetaT;
    const vsLoop = (vsT) => { this.thS = clamp(this.thS + 0.0008 * (vsT - S.vs) * dt, -12, 12); return clamp(3 + 0.0035 * (vsT - S.vs) + this.thS, -14, 15); };
    if (T.vert === 'alt') thetaT = vsLoop(clamp((T.alt - a) * 1.5, -700, 700));
    else if (T.vert === 'vs') thetaT = vsLoop(T.vs);
    else if (T.vert === 'ias') {
      const e = S.ias - T.speed;
      if (this.thSp === null) this.thSp = S.th - 0.35 * e;
      this.thSp = clamp(this.thSp + 0.05 * e * dt, -15, 14); thetaT = clamp(this.thSp + 0.35 * e, -15, 15);
    } else if (T.vert === 'pitch') thetaT = T.theta;
    else if (T.vert === 'stall') { if (this.stallTh === null) this.stallTh = S.th; this.stallTh = Math.min(this.stallTh + 1.0 * dt, 24); thetaT = this.stallTh; }
    if (T.vert !== 'ias') this.thSp = null;
    if (T.vert !== 'stall') this.stallTh = null;
    if (T.vert !== 'alt' && T.vert !== 'vs') this.thS = S.th - 3;
    if (T.protect && !S.gnd && S.ias < 57) thetaT = Math.min(thetaT, -2);
    if (T.vert !== 'stall') thetaT = clamp(thetaT, -15, 20);
    // Safety, whatever the targets say: an upset, an overspeed, or the ground coming up fast ends in a wings-level recovery and a climb.
    const agl = this.aglFt();
    const upset = !S.gnd && !T.lowOk && (Math.abs(S.ph) > 75 || S.th < -30 || S.ias > 160 || (agl < 1500 && S.vs < -2000) || (agl < 600 && S.vs < -900) || agl < 350);
    if (upset && !this.recovering) { this.recovering = true; this.recoveries = (this.recoveries ?? 0) + 1; this.log(`RECOVERY ias=${S.ias.toFixed(0)} th=${S.th.toFixed(0)} ph=${S.ph.toFixed(0)} vs=${S.vs.toFixed(0)} agl=${agl.toFixed(0)}`); }
    if (this.recovering) {
      this.bankCmd = 0;
      r = clamp(0.04 * (0 - S.ph) - 0.012 * S.P, -1, 1);
      thetaT = Math.abs(S.ph) > 50 ? Math.min(S.th, 0) : S.ias < 65 ? -2 : 7;
      this.thrOut = S.ias > 125 && S.th < 0 ? 0 : 1;
      if (Math.abs(S.ph) < 10 && S.vs > 100 && S.ias > 70 && S.ias < 140 && agl > 900) {
        this.recovering = false; this.log('RECOVERED');
        Object.assign(T, { lat: 'hdg', hdg: S.psi, vert: 'alt', alt: this.alt(), thrMode: 'auto', speed: 100, rud: 'coord', protect: true });
        this.thS = S.th - 3; this.thrI = 0;
      }
    }
    this.thetaT = thetaT;
    let y = 0;
    if (T.vert !== 'free') { const e = thetaT - S.th; this.I = clamp(this.I + 0.012 * e * dt, -0.5, 0.5); y = clamp((T.pitchGain ?? 1) * 0.05 * e + this.I - 0.02 * S.Q, -0.8, 0.9); }
    if (T.vert === 'alt' || T.vert === 'vs' || T.vert === 'ias') { const d = 0.05 * y * dt; this.trim = clamp(this.trim + d, -1, 1); this.I -= d * 0.6; }

    // Power.
    if (this.recovering) { /* power was set by the recovery */ }
    else if (T.thrMode === 'auto') { const e = T.speed - S.ias; this.thrI = clamp(this.thrI + 0.01 * e * dt, -0.6, 0.45); this.thrOut = clamp(0.55 + 0.03 * e + this.thrI, 0, 1); }
    else if (T.thrMode === 'rpm') { const e = T.rpm - S.rpm; this.thrOut = clamp(this.thrOut + 0.0004 * e * dt, 0, 1); }
    else { this.thrOut += clamp(T.thr - this.thrOut, -0.5 * dt, 0.5 * dt); this.thrI = clamp(this.thrOut - 0.55, -0.6, 0.45); }

    // Rudder. Positive pedal is right. The ball (slip_deg) and beta were calibrated in flight: see SIGN.
    let h;
    if (T.rud === 'fixed') { h = T.pedal; this.rudI = 0; }
    else if (T.rud === 'beta') { this.rudI = clamp(this.rudI + SIGN.beta * 0.06 * (T.beta - S.beta) * dt, -0.9, 0.9); h = clamp(this.rudI, -1, 1); }
    else if (T.rud === 'align') { const e = norm(T.alignHdg - S.psi); this.rudI = clamp(this.rudI + 0.03 * e * dt, -0.7, 0.7); h = clamp(0.07 * e - 0.04 * S.R + this.rudI, -1, 1); }
    else if (T.rud === 'yaw') { this.rudI = clamp(this.rudI + 0.05 * (0 - S.R) * dt, -0.9, 0.9); h = clamp(this.rudI - 0.03 * S.R, -1, 1); }
    else { this.rudI = clamp(this.rudI + SIGN.slip * 0.02 * S.slip * dt, -0.5, 0.5); h = clamp(this.rudI + SIGN.slip * 0.03 * S.slip, -0.6, 0.6); }
    // On the ground the pedals steer: along the line when there is one and T.steer says so, else as told. The aileron is as told (into a crosswind).
    if (S.gnd) { h = T.steer && T.line ? clamp((T.pedal ?? 0) - 0.03 * S.xt - 0.1 * norm(S.psi - T.line.hdg) - 0.02 * S.R, -0.8, 0.8) : T.pedal ?? 0; r = T.groundRoll ?? 0; }

    const dr = [{ id: this.#wid.y, value: y }, { id: this.#wid.r, value: r }, { id: this.#wid.h, value: h }, { id: this.#wid.thr, value: this.thrOut },
      { id: this.#wid.trim, value: this.trim }, { id: this.#thuse, index: 0, value: this.thrOut }, { id: this.#wid.flap, value: T.flap }];
    this.#ws.send(JSON.stringify({ req_id: this.#req++, type: 'dataref_set_values', params: { datarefs: dr } }));
    if (this.#tick++ % 20 === 0) this.log(`  ${T.lat}/${T.vert}/${T.thrMode}/${T.rud} ias=${S.ias.toFixed(0)}/${T.speed} th=${S.th.toFixed(1)}/${thetaT.toFixed(1)} ph=${S.ph.toFixed(0)}/${this.bankCmd.toFixed(0)} vs=${S.vs.toFixed(0)} alt=${a.toFixed(0)}/${T.alt?.toFixed(0)} agl=${this.aglFt().toFixed(0)} hdg=${S.psi.toFixed(0)} R=${S.R.toFixed(1)} beta=${S.beta.toFixed(1)} slip=${S.slip.toFixed(1)} y=${y.toFixed(2)} thr=${this.thrOut.toFixed(2)} rpm=${S.rpm?.toFixed(0)} h=${h.toFixed(2)} flap=${T.flap} stall=${S.stall} trim=${this.trim.toFixed(2)}`);
  }
}

/** Which way the rudder moves the ball and the sideslip angle. Set from a calibration flight. */
// Measured on the REP C172: right pedal moves both the ball reading and beta positive.
export const SIGN = { slip: -1, beta: 1 };
