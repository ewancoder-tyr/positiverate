/** Reads an AC3D (.ac) file into a tree of objects. Only what a FlightGear aircraft model uses is understood. */
export function parseAc(text) {
  const lines = text.split(/\r?\n/);
  let at = 0;
  if (!lines[at++].startsWith('AC3D')) throw new Error('Not an AC3D file');

  const materials = [];
  while (lines[at].startsWith('MATERIAL')) {
    const m = lines[at++].match(/^MATERIAL "(.*)" rgb (\S+) (\S+) (\S+) .* trans (\S+)/);
    materials.push({ name: m[1], rgb: [+m[2], +m[3], +m[4]], trans: +m[5] });
  }

  const readObject = () => {
    const object = { type: lines[at++].split(' ')[1], name: '', loc: [0, 0, 0], texture: null, crease: 30, vertices: [], surfaces: [], kids: [] };
    for (;;) {
      const line = lines[at++];
      const [key, ...rest] = line.split(' ');
      if (key === 'name') object.name = JSON.parse(rest.join(' '));
      else if (key === 'data') {
        // The data is counted in characters and may span lines.
        let left = +rest[0];
        while (left > 0) left -= lines[at++].length + 1;
      } else if (key === 'texture') object.texture = JSON.parse(rest.join(' '));
      else if (key === 'crease') object.crease = +rest[0];
      else if (key === 'loc') object.loc = rest.map(Number);
      else if (key === 'rot') {
        if (rest.join(' ') !== '1 0 0 0 1 0 0 0 1') throw new Error(`Rotated object ${object.name}: not supported`);
      } else if (key === 'numvert') {
        for (let i = +rest[0]; i > 0; i--) object.vertices.push(lines[at++].trim().split(/\s+/).map(Number));
      } else if (key === 'numsurf') {
        for (let i = +rest[0]; i > 0; i--) {
          const surface = { flags: parseInt(lines[at++].split(' ')[1], 16), material: 0, refs: [] };
          for (;;) {
            const [k, v] = lines[at++].split(' ');
            if (k === 'mat') surface.material = +v;
            else if (k === 'refs') {
              for (let r = +v; r > 0; r--) surface.refs.push(lines[at++].trim().split(/\s+/).map(Number));
              break;
            }
          }
          object.surfaces.push(surface);
        }
      } else if (key === 'kids') {
        for (let i = +rest[0]; i > 0; i--) object.kids.push(readObject());
        return object;
      }
    }
  };

  return { materials, world: readObject() };
}
