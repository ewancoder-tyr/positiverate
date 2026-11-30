// Takes off by teleport, holds level, and measures which way the rudder moves the ball and the sideslip. Leaves the pilot holding level until <dir>/stop exists.
import { Pilot } from './auto.mjs'; import { get, set, cmd } from './xp.mjs'; import { existsSync, rmSync } from 'node:fs';
const dir = process.argv[2]; const W = (ms) => new Promise((r) => setTimeout(r, ms));
rmSync(dir + '/stop', { force: true });
const p = new Pilot(dir + '/calib.log'); await p.start();
if (await get('sim/time/paused')) await cmd('sim/operation/pause_toggle', 0);
if (p.S.gnd) { const r = await fetch('http://localhost:4300/api/courses/positive-rate-ppl/exercises/straight-level/setup', { method: 'POST' }); console.log('setup', r.status); }
await W(3000); p.reset(); p.aim({ speed: 100 });
for (let i = 0; i < 40; i++) { await W(1000); if (i % 5 === 0) console.log(`t=${i} ias=${p.S.ias.toFixed(1)} vs=${p.S.vs.toFixed(0)} ph=${p.S.ph.toFixed(1)} th=${p.S.th.toFixed(1)} alt=${p.alt().toFixed(0)} slip=${p.S.slip.toFixed(2)} beta=${p.S.beta.toFixed(2)} active=${p.active}`); }
if (process.argv[3] === 'rudder') {
  p.aim({ rud: 'fixed', pedal: 0.3 }); await W(5000); console.log(`RIGHT PEDAL 0.3: slip=${p.S.slip.toFixed(2)} beta=${p.S.beta.toFixed(2)} R=${p.S.R.toFixed(2)}`);
  p.aim({ rud: 'fixed', pedal: -0.3 }); await W(5000); console.log(`LEFT PEDAL 0.3: slip=${p.S.slip.toFixed(2)} beta=${p.S.beta.toFixed(2)} R=${p.S.R.toFixed(2)}`);
  p.aim({ rud: 'fixed', pedal: 0 }); await W(4000); console.log(`NEUTRAL: slip=${p.S.slip.toFixed(2)} beta=${p.S.beta.toFixed(2)}`);
  p.aim({ rud: 'coord' });
}
while (!existsSync(dir + '/stop')) await W(500);
await p.stop(); console.log('stopped, override', await get('sim/operation/override/override_joystick')); process.exit(0);
