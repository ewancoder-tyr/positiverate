// Tries to start the REP C172's engine from cold, the way the POH does, and prints what the engine does.
import { get, set, cmd } from './xp.mjs';
const W = (ms) => new Promise((r) => setTimeout(r, ms));
const show = async (label) => console.log(label, 'rpm', (await get('sim/cockpit2/engine/indicators/engine_speed_rpm'))[0].toFixed(0), 'running', (await get('sim/flightmodel/engine/ENGN_running'))[0],
  'fuelAvail', await get('simcoders/rep/engine/fuelline/fuel_available_0'), 'press', Number(await get('simcoders/rep/engine/fuelline/press_psi_0')).toFixed(1), 'batt', await get('simcoders/rep/electrical/battery/on_0'),
  'mix', await get('sim/cockpit2/engine/actuators/mixture_ratio_all'), 'key', (await get('sim/cockpit2/engine/actuators/ignition_key'))[0], 'pump', await get('simcoders/rep/engine/electrical_fuelpump/on_0'), 'sel', await get('sim/cockpit2/fuel/fuel_tank_selector'), 'ff', await get('simcoders/rep/indicators/fuel/fuel_flow_0'));
await set('sim/cockpit2/controls/parking_brake_ratio', 1);
await show('before');
await set('sim/cockpit2/electrical/battery_on', 1, 0);
await set('sim/cockpit2/fuel/fuel_tank_selector', 4);
await cmd('simcoders/rep/fuelselector/shutoff_on', 0.1); await W(500);
await set('sim/cockpit2/engine/actuators/throttle_ratio_all', 0.2);
await set('sim/cockpit2/engine/actuators/mixture_ratio_all', 1);
await set('sim/cockpit2/engine/actuators/fuel_pump_on', 1, 0); await W(4000);
await show('primed');
await set('sim/cockpit2/engine/actuators/fuel_pump_on', 0, 0);
await set('sim/cockpit2/engine/actuators/ignition_key', 4, 0);
cmd('sim/starters/engage_starter_1', 10).catch(() => undefined);
for (let i = 0; i < 6; i++) { await W(2000); await show('cranking ' + i); }
await set('sim/cockpit2/engine/actuators/ignition_key', 3, 0);
await W(4000); await show('after');
await set('sim/cockpit2/engine/actuators/throttle_ratio_all', 0.5); await W(6000); await show('throttle 50%');
await set('sim/cockpit2/engine/actuators/throttle_ratio_all', 0.05); await W(3000); await show('idle');
