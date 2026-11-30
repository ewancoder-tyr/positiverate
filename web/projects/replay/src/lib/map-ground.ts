import type * as THREE_NS from 'three';
import { ElevationTiles } from './elevation-tiles';

const TILE_URL = 'https://tile.openstreetmap.org';
/**
 * Aerial photographs of the United States (USDA and USGS, The National Map): public domain, no key, up to zoom 16.
 * Outside its coverage it answers 404, or over open sea a transparent PNG instead of a JPEG; those tiles come from OpenStreetMap.
 */
const SATELLITE_URL = 'https://basemap.nationalmap.gov/arcgis/rest/services/USGSImageryOnly/MapServer/tile';

export type Imagery = 'streets' | 'satellite';
/** For the credit. */
export type ImagerySource = 'osm' | 'usgs';
const RAD = Math.PI / 180;
const EARTH = 6371000;
const EQUATOR = 40075016;
const MAX_ZOOM = 16;
const MIN_ZOOM = 2;
/** Each layer is four times coarser than the one before, so together they reach the horizon. */
const LAYERS = 4;
const LAYER_RADIUS = 2;
/** Preloading takes only the tiles touching the one under the aircraft. */
const PRELOAD_RADIUS = 1;
const MIN_VIEW_HEIGHT_M = 150;
const TILE_WIDTH_PER_HEIGHT = 0.75;
const MAX_LOADING = 4;
const MAX_CACHED = 400;
/** Sits above the plain ground and grid, and below the runway. Finest zoom is painted first. */
const RENDER_ORDER = -2.9;
/** Cells across a terrain tile's grid. */
const TERRAIN_SEGMENTS = 32;
/** Neighboring tiles read their edges from different images, so each is drawn a little larger to close the seams. */
const SEAM_OVERLAP = 1.004;

/**
 * Fades the map into the plain ground, then draws grid lines one pixel wide wherever the ground is (on slopes too), as strong as the map
 * is faded. Cells smaller than a few pixels fade out, so the distance doesn't shimmer.
 */
const GRID_GLSL = `
\tdiffuseColor.rgb = mix(plainColor, diffuseColor.rgb, mapShare);
\tvec2 cell = vGround / gridSpacing;
\tvec2 perPixel = fwidth(cell);
\tvec2 fromLine = abs(fract(cell - 0.5) - 0.5) / perPixel;
\tfloat onLine = 1.0 - min(min(fromLine.x, fromLine.y), 1.0);
\tfloat readable = 1.0 - smoothstep(0.08, 0.25, max(perPixel.x, perPixel.y));
\tdiffuseColor.rgb = mix(diffuseColor.rgb, gridColor, onLine * readable * (1.0 - mapShare));
`;

export interface GroundOptions {
  terrain: boolean;
  /** The scene's zero, in meters above sea level. */
  zeroMslM: number;
  /** Shared, so what was fetched while the replay loaded is already there. */
  elevation: ElevationTiles;
  /** The map fades into this as it is made less opaque. */
  plainColor: string;
  /** The grid is drawn into the map so it lies on the hills, and shows as much as the map is faded. */
  gridSpacingM: number;
  gridColor: string;
  /** What the scene's lights multiply a level surface's color by. The map is darkened by as much, so level ground shows its true colors. */
  lightOnLevel: number;
  imagery: Imagery;
  /** Called for each tile's picture that arrives, so the replay credits only what it shows. */
  onImagery: (source: ImagerySource) => void;
}

interface Tile {
  key: string;
  z: number;
  x: number;
  y: number;
  distance: number;
}

interface Loaded {
  mesh: THREE_NS.Mesh;
  material: THREE_NS.MeshLambertMaterial;
  texture: THREE_NS.Texture;
  /** Its own grid when it follows the terrain; the shared flat square otherwise. */
  geometry?: THREE_NS.BufferGeometry;
}

/**
 * A few rings of tiles at each of four zooms, each four times coarser, so together they reach the horizon.
 * Coarsest and nearest first, so the view fills in quickly and sharpens.
 */
export function tilesAround(lat: number, lon: number, heightM: number, radius = LAYER_RADIUS): Tile[] {
  const targetWidth = Math.max(heightM, MIN_VIEW_HEIGHT_M) * TILE_WIDTH_PER_HEIGHT;
  const ideal = Math.log2((EQUATOR * Math.max(0.05, Math.cos(lat * RAD))) / targetWidth);
  // Even zooms only: small height changes then reuse the same tiles instead of fetching new ones.
  const finest = Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, 2 * Math.ceil(ideal / 2)));

  const tiles: Tile[] = [];
  for (let layer = LAYERS - 1; layer >= 0; layer--) {
    const z = finest - layer * 2;
    if (z < MIN_ZOOM) continue;
    const count = 2 ** z;
    const fx = ((lon + 180) / 360) * count;
    const fy = ((1 - Math.asinh(Math.tan(lat * RAD)) / Math.PI) / 2) * count;
    const layerTiles: Tile[] = [];
    for (let y = Math.floor(fy) - radius; y <= Math.floor(fy) + radius; y++) {
      if (y < 0 || y >= count) continue;
      for (let x = Math.floor(fx) - radius; x <= Math.floor(fx) + radius; x++) {
        layerTiles.push({ key: `${z}/${x}/${y}`, z, x, y, distance: Math.hypot(x + 0.5 - fx, y + 0.5 - fy) });
      }
    }
    tiles.push(...layerTiles.sort((a, b) => a.distance - b.distance));
  }
  return tiles;
}

/**
 * Fetches the heights the opening view needs most: the tiles right around a place at each zoom.
 * The outer rings follow once the replay is drawn; all of them at once would be some 5 MB, too long to wait for.
 * Never rejects.
 */
export async function preloadTerrain(elevation: ElevationTiles, lat: number, lon: number, heightM: number): Promise<void> {
  await Promise.all(tilesAround(lat, lon, heightM, PRELOAD_RADIUS).map((t) => elevation.grid(t.z, t.x, t.y, TERRAIN_SEGMENTS)));
}

function tileLat(y: number, z: number): number {
  return Math.atan(Math.sinh(Math.PI * (1 - (2 * y) / 2 ** z))) / RAD;
}

/**
 * Map tiles on the ground, in the same east/north frame as the flight path, flat or raised on the terrain.
 * If tiles can't load, the plain ground stays; if heights can't, the tile lies flat.
 * Opacity fades the map into the plain ground's color rather than making it see-through, so the terrain keeps its shape and shading.
 */
export class MapGround {
  private readonly loaded = new Map<string, Loaded>();
  private readonly loading = new Set<string>();
  private readonly failed = new Set<string>();
  private readonly geometry: THREE_NS.PlaneGeometry;
  private readonly loader: THREE_NS.TextureLoader;
  private readonly group: THREE_NS.Group;
  private readonly cosLat: number;
  /** Shared by every tile's shader, so one write fades the whole map. */
  private readonly mapShare: { value: number };
  private readonly plainColor: THREE_NS.Color;
  private queue: Tile[] = [];
  private signature = '';
  private disposed = false;
  /** Counts each time the tiles are thrown away, so a tile that arrives late for the old mode is dropped. */
  private generation = 0;
  /** How far the elevation data's ground is above the sim's, where the recording shows both. The terrain is lowered by as much. */
  private datumOffsetM = 0;

  constructor(
    private readonly three: typeof THREE_NS,
    private readonly scene: THREE_NS.Scene,
    private readonly originLat: number,
    private readonly originLon: number,
    private readonly maxAnisotropy: number,
    private readonly onTileLoaded: () => void,
    private readonly options: GroundOptions,
    private opacity = 1,
  ) {
    this.cosLat = Math.cos(originLat * RAD);
    this.geometry = new three.PlaneGeometry(1, 1);
    this.geometry.rotateX(-Math.PI / 2);
    this.loader = new three.TextureLoader();
    this.mapShare = { value: opacity };
    this.plainColor = new three.Color(options.plainColor);
    this.group = new three.Group();
    this.group.visible = this.shown();
    scene.add(this.group);
  }

  get terrain(): boolean {
    return this.options.terrain;
  }

  /** The tiles are fetched again. */
  setImagery(imagery: Imagery): void {
    if (imagery === this.options.imagery) return;
    this.options.imagery = imagery;
    this.clear();
  }

  setTerrain(terrain: boolean): void {
    if (terrain === this.options.terrain) return;
    this.options.terrain = terrain;
    this.clear();
    this.group.visible = this.shown();
    this.group.position.y = terrain ? -this.datumOffsetM : 0;
  }

  /**
   * Lines the terrain up with the sim where the sim's ground height is known (the aircraft was on it).
   * The elevation data and X-Plane's ground can differ by meters, enough to bury a runway and the path along it.
   */
  async calibrate(latDeg: number, lonDeg: number, simGroundMslM: number): Promise<void> {
    const dataM = await this.options.elevation.heightAt(latDeg, lonDeg);
    if (dataM === null || this.disposed) return;
    this.datumOffsetM = dataM - simGroundMslM;
    if (this.options.terrain) this.group.position.y = -this.datumOffsetM;
    this.onTileLoaded();
  }

  /** Takes the ground point under the view and the camera's height. Cheap when nothing has changed. */
  update(east: number, north: number, heightM: number): void {
    if (!this.shown()) return;
    const wanted = this.wantedTiles(east, north, heightM);
    const signature = wanted.map((t) => t.key).join();
    if (signature === this.signature) return;
    this.signature = signature;

    const keys = new Set(wanted.map((t) => t.key));
    for (const [key, tile] of this.loaded) tile.mesh.visible = keys.has(key);
    this.queue = wanted.filter((t) => !this.loaded.has(t.key) && !this.loading.has(t.key) && !this.failed.has(t.key));
    this.pump();
    this.evict(keys);
  }

  /** 0 shows only the plain ground (and, with terrain, its shape). Without terrain, 0 stops fetching tiles. */
  setOpacity(opacity: number): void {
    this.opacity = opacity;
    this.mapShare.value = opacity;
    this.group.visible = this.shown();
    if (!this.shown()) {
      this.queue = [];
      this.signature = '';
    }
  }

  dispose(): void {
    this.disposed = true;
    this.clear();
    this.scene.remove(this.group);
    this.geometry.dispose();
  }

  /** The map still draws at zero opacity with terrain: it gives the ground its shape. */
  private shown(): boolean {
    return this.opacity > 0 || this.options.terrain;
  }

  private clear(): void {
    this.generation++;
    this.loading.clear();
    this.queue = [];
    this.signature = '';
    for (const tile of this.loaded.values()) this.release(tile);
    this.loaded.clear();
    this.failed.clear();
  }

  private wantedTiles(east: number, north: number, heightM: number): Tile[] {
    return tilesAround(this.originLat + north / (RAD * EARTH), this.originLon + east / (RAD * EARTH * this.cosLat), heightM);
  }

  private pump(): void {
    while (this.loading.size < MAX_LOADING && this.queue.length) this.load(this.queue.shift()!);
  }

  private load(tile: Tile): void {
    this.loading.add(tile.key);
    const terrain = this.options.terrain;
    const generation = this.generation;
    const count = 2 ** tile.z;
    const wrappedX = ((tile.x % count) + count) % count;
    const texture = this.picture(tile.z, wrappedX, tile.y);
    const heights = terrain ? this.options.elevation.grid(tile.z, tile.x, tile.y, TERRAIN_SEGMENTS) : Promise.resolve(null);
    Promise.all([texture, heights]).then(
      ([{ texture: loadedTexture, source }, loadedHeights]) => {
        // The map was closed or switched meanwhile.
        if (this.disposed || generation !== this.generation) {
          release(loadedTexture);
          return;
        }
        this.loading.delete(tile.key);
        // Credited only once shown: a tile asked for before a change of imagery is thrown away above, unseen.
        this.options.onImagery(source);
        this.place(tile, loadedTexture, loadedHeights);
        this.pump();
        this.onTileLoaded();
      },
      () => {
        if (this.disposed || generation !== this.generation) return;
        this.loading.delete(tile.key);
        this.failed.add(tile.key);
        this.pump();
      },
    );
  }

  private async picture(z: number, x: number, y: number): Promise<{ texture: THREE_NS.Texture; source: ImagerySource }> {
    if (this.options.imagery === 'satellite') {
      const photo = await this.photograph(z, x, y);
      if (photo) return { texture: photo, source: 'usgs' };
    }
    return { texture: await this.loader.loadAsync(`${TILE_URL}/${z}/${x}/${y}.png`), source: 'osm' };
  }

  /** Null where there is none. The service's addresses put the row before the column. */
  private async photograph(z: number, x: number, y: number): Promise<THREE_NS.Texture | null> {
    try {
      const response = await fetch(`${SATELLITE_URL}/${z}/${y}/${x}`);
      if (response.status !== 200 || !response.headers.get('content-type')?.includes('jpeg')) return null;
      // Upside down, as WebGL can't turn an ImageBitmap over the way it does an image element.
      const bitmap = await createImageBitmap(await response.blob(), { imageOrientation: 'flipY' });
      const texture = new this.three.Texture(bitmap);
      texture.flipY = false;
      texture.needsUpdate = true;
      return texture;
    } catch {
      return null;
    }
  }

  private place(tile: Tile, texture: THREE_NS.Texture, heights: Float32Array | null): void {
    const THREE = this.three;
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.anisotropy = this.maxAnisotropy;

    const west = ((tile.x / 2 ** tile.z) * 360 - 180 - this.originLon) * RAD * EARTH * this.cosLat;
    const east = (((tile.x + 1) / 2 ** tile.z) * 360 - 180 - this.originLon) * RAD * EARTH * this.cosLat;
    const north = (tileLat(tile.y, tile.z) - this.originLat) * RAD * EARTH;
    const south = (tileLat(tile.y + 1, tile.z) - this.originLat) * RAD * EARTH;

    const geometry = heights ? this.terrainGeometry(heights) : undefined;
    const material = this.material(texture);
    const mesh = new THREE.Mesh(geometry ?? this.geometry, material);
    const overlap = geometry ? SEAM_OVERLAP : 1;
    mesh.position.set((west + east) / 2, geometry ? 0 : -0.05, -(north + south) / 2);
    mesh.scale.set((east - west) * overlap, 1, (north - south) * overlap);
    mesh.renderOrder = RENDER_ORDER + (MAX_ZOOM - tile.z) / 100;
    mesh.visible = this.signature.split(',').includes(tile.key);
    this.group.add(mesh);
    this.loaded.set(tile.key, { mesh, material, texture, geometry });
  }

  /** A unit square, north edge first, raised to heights in meters above the scene's zero. */
  private terrainGeometry(heights: Float32Array): THREE_NS.BufferGeometry {
    const geometry = new this.three.PlaneGeometry(1, 1, TERRAIN_SEGMENTS, TERRAIN_SEGMENTS);
    geometry.rotateX(-Math.PI / 2);
    // The plane's vertices run row by row from its north edge, the same order as the heights.
    const position = geometry.getAttribute('position');
    for (let i = 0; i < position.count; i++) position.setY(i, heights[i] - this.options.zeroMslM);
    geometry.computeVertexNormals();
    return geometry;
  }

  /**
   * Lit, so hills show; darkened by the light on level ground, so flat land keeps the map's colors.
   * The stencil lets only the finest tile paint each pixel. With terrain the tiles also hide what lies behind them.
   */
  private material(texture: THREE_NS.Texture): THREE_NS.MeshLambertMaterial {
    const THREE = this.three;
    const material = new THREE.MeshLambertMaterial({
      map: texture,
      color: new THREE.Color(1, 1, 1).multiplyScalar(1 / this.options.lightOnLevel),
      depthWrite: this.options.terrain,
      stencilWrite: true,
      stencilRef: 1,
      stencilFunc: THREE.NotEqualStencilFunc,
      stencilZPass: THREE.ReplaceStencilOp,
    });
    // The plain ground is lit the same way, so the map fades to its color before lighting. The grid was drawn unlit, so it is darkened.
    const plain = this.plainColor;
    const grid = new THREE.Color(this.options.gridColor).multiplyScalar(1 / this.options.lightOnLevel);
    material.onBeforeCompile = (shader) => {
      shader.uniforms['mapShare'] = this.mapShare;
      shader.uniforms['plainColor'] = { value: plain };
      shader.uniforms['gridColor'] = { value: grid };
      shader.uniforms['gridSpacing'] = { value: this.options.gridSpacingM };
      shader.vertexShader =
        'varying vec2 vGround;\n' +
        shader.vertexShader.replace('#include <project_vertex>', '#include <project_vertex>\n\tvGround = (modelMatrix * vec4(transformed, 1.0)).xz;');
      shader.fragmentShader =
        'uniform float mapShare;\nuniform vec3 plainColor;\nuniform vec3 gridColor;\nuniform float gridSpacing;\nvarying vec2 vGround;\n' +
        shader.fragmentShader.replace('#include <map_fragment>', '#include <map_fragment>\n' + GRID_GLSL);
    };
    return material;
  }

  /** Oldest hidden tiles go first. A Map iterates in insertion order. */
  private evict(keep: Set<string>): void {
    let excess = this.loaded.size - MAX_CACHED;
    for (const [key, tile] of this.loaded) {
      if (excess <= 0) break;
      if (keep.has(key)) continue;
      this.release(tile);
      this.loaded.delete(key);
      excess--;
    }
  }

  private release(tile: Loaded): void {
    this.group.remove(tile.mesh);
    tile.material.dispose();
    release(tile.texture);
    tile.geometry?.dispose();
  }
}

/** Also closes the ImageBitmap behind the texture, which the browser holds until closed. */
function release(texture: THREE_NS.Texture): void {
  texture.dispose();
  const image = texture.image as { close?: () => void } | undefined;
  image?.close?.();
}
