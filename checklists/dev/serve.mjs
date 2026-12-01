// Serves the production build (dist/checklists/browser) as the deployed site does: any path that is not a
// file gets index.html. Unlike `npm start`, this runs the service worker, so installing and offline use can be tried.
//   npm run build && node dev/serve.mjs [port]
import { createReadStream, existsSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..', 'dist', 'checklists', 'browser');
const TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript',
  '.css': 'text/css',
  '.json': 'application/json',
  '.webmanifest': 'application/manifest+json',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.ico': 'image/x-icon',
  '.woff2': 'font/woff2',
  '.woff': 'font/woff',
};

export function serve(port) {
  if (!existsSync(ROOT)) throw new Error('No build to serve: run `npm run build` first.');
  const server = createServer((request, response) => {
    const path = normalize(decodeURIComponent(new URL(request.url, 'http://localhost').pathname));
    const asked = join(ROOT, path);
    const isFile = asked.startsWith(ROOT) && existsSync(asked) && statSync(asked).isFile();
    const file = isFile ? asked : join(ROOT, 'index.html');
    response.writeHead(200, {
      'Content-Type': TYPES[extname(file)] ?? 'application/octet-stream',
      'Cache-Control': 'no-cache',
    });
    createReadStream(file).pipe(response);
  });
  return new Promise((resolve) => server.listen(port, () => resolve(server)));
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const port = Number(process.argv[2] ?? 4311);
  await serve(port);
  console.log(`http://localhost:${port}`);
}
