// Draws the app's icons from public/icons/source/icon.svg, and favicon.ico from public/favicon.svg.
//   npm run icons
// Needs rsvg-convert (librsvg) and magick (ImageMagick). The results are committed: the build does not run this.
import { execFileSync } from 'node:child_process';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const PUBLIC = join(dirname(fileURLToPath(import.meta.url)), '..', 'public');
const source = join(PUBLIC, 'icons', 'source', 'icon.svg');
const png = (from, size, to) => execFileSync('rsvg-convert', ['-w', size, '-h', size, from, '-o', to]);

for (const size of [72, 96, 128, 144, 152, 192, 384, 512])
  png(source, size, join(PUBLIC, 'icons', `icon-${size}x${size}.png`));
png(source, 180, join(PUBLIC, 'icons', 'apple-touch-icon.png'));

const favicon = join(PUBLIC, 'favicon-48.png');
png(join(PUBLIC, 'favicon.svg'), 48, favicon);
execFileSync('magick', [favicon, join(PUBLIC, 'favicon.ico')]);
execFileSync('rm', [favicon]);
