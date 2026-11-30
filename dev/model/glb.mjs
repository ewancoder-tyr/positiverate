/** Collects meshes, materials, and images, and writes them as one binary glTF (.glb) file. */
export class GlbWriter {
  #json = { asset: { version: '2.0' }, scene: 0, scenes: [{ nodes: [] }], nodes: [], meshes: [], materials: [], accessors: [], bufferViews: [], buffers: [{ byteLength: 0 }] };
  #chunks = [];
  #length = 0;

  constructor(asset) {
    Object.assign(this.#json.asset, asset);
  }

  #view(bytes, target) {
    const padded = Buffer.alloc(Math.ceil(bytes.byteLength / 4) * 4);
    Buffer.from(bytes.buffer, bytes.byteOffset, bytes.byteLength).copy(padded);
    this.#json.bufferViews.push({ buffer: 0, byteOffset: this.#length, byteLength: bytes.byteLength, ...(target ? { target } : {}) });
    this.#chunks.push(padded);
    this.#length += padded.length;
    return this.#json.bufferViews.length - 1;
  }

  #accessor(array, type, size, target, bounds) {
    const accessor = { bufferView: this.#view(array, target), componentType: array instanceof Float32Array ? 5126 : 5125, count: array.length / size, type };
    if (bounds) {
      accessor.min = Array.from({ length: size }, (_, k) => array.reduce((m, v, i) => (i % size === k ? Math.min(m, v) : m), Infinity));
      accessor.max = Array.from({ length: size }, (_, k) => array.reduce((m, v, i) => (i % size === k ? Math.max(m, v) : m), -Infinity));
    }
    this.#json.accessors.push(accessor);
    return this.#json.accessors.length - 1;
  }

  image(bytes, mimeType) {
    this.#json.images ??= [];
    this.#json.textures ??= [];
    this.#json.samplers ??= [{ magFilter: 9729, minFilter: 9987, wrapS: 10497, wrapT: 10497 }];
    this.#json.images.push({ bufferView: this.#view(bytes), mimeType });
    this.#json.textures.push({ source: this.#json.images.length - 1, sampler: 0 });
    return this.#json.textures.length - 1;
  }

  material(material) {
    this.#json.materials.push(material);
    return this.#json.materials.length - 1;
  }

  /** `primitives` each have positions, normals, uvs (flat number arrays), indices, and a material index. */
  mesh(name, primitives) {
    this.#json.meshes.push({
      name,
      primitives: primitives.map((p) => ({
        attributes: {
          POSITION: this.#accessor(new Float32Array(p.positions), 'VEC3', 3, 34962, true),
          NORMAL: this.#accessor(new Float32Array(p.normals), 'VEC3', 3, 34962),
          TEXCOORD_0: this.#accessor(new Float32Array(p.uvs), 'VEC2', 2, 34962),
        },
        indices: this.#accessor(new Uint32Array(p.indices), 'SCALAR', 1, 34963),
        material: p.material,
      })),
    });
    return this.#json.meshes.length - 1;
  }

  node(node, parent) {
    this.#json.nodes.push(node);
    const index = this.#json.nodes.length - 1;
    if (parent === undefined) this.#json.scenes[0].nodes.push(index);
    else (this.#json.nodes[parent].children ??= []).push(index);
    return index;
  }

  bytes() {
    this.#json.buffers[0].byteLength = this.#length;
    let json = Buffer.from(JSON.stringify(this.#json));
    json = Buffer.concat([json, Buffer.alloc((4 - (json.length % 4)) % 4, 0x20)]);
    const bin = Buffer.concat(this.#chunks);
    const header = Buffer.alloc(12);
    header.writeUInt32LE(0x46546c67, 0);
    header.writeUInt32LE(2, 4);
    header.writeUInt32LE(12 + 8 + json.length + 8 + bin.length, 8);
    const chunk = (type, data) => {
      const head = Buffer.alloc(8);
      head.writeUInt32LE(data.length, 0);
      head.writeUInt32LE(type, 4);
      return Buffer.concat([head, data]);
    };
    return Buffer.concat([header, chunk(0x4e4f534a, json), chunk(0x004e4942, bin)]);
  }
}
