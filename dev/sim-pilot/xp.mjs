export const B='http://localhost:8086/api/v3';
export async function id(n){const r=await fetch(`${B}/datarefs?filter[name]=${n}`);if(!r.ok)return null;const j=await r.json();return j.data[0]??null;}
export async function get(n){const d=await id(n);if(!d)return 'MISSING';const r=await (await fetch(`${B}/datarefs/${d.id}/value`)).json();return r.data;}
export async function cmdId(n){const r=await fetch(`${B}/commands?filter[name]=${n}`);if(!r.ok)return null;const j=await r.json();return j.data[0]?.id??null;}
export async function set(n,value,index){const d=await id(n);if(!d)throw new Error('missing '+n);const q=index===undefined?'':`?index=${index}`;const r=await fetch(`${B}/datarefs/${d.id}/value${q}`,{method:'PATCH',headers:{'Content-Type':'application/json'},body:JSON.stringify({data:value})});if(!r.ok)throw new Error(n+' '+r.status+' '+await r.text());}
export async function cmd(n,duration){const c=await cmdId(n);const r=await fetch(`${B}/command/${c}/activate`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({duration})});if(!r.ok)throw new Error(n+' '+r.status+' '+await r.text());}
