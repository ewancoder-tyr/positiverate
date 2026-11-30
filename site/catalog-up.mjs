// Copies a local catalog folder to the public website: `node site/catalog-up.mjs <folder>`.
//
// The folder is the one `positiverate-publish` writes into: index.json and the course archives. Everything in it
// goes up except names that start with a dot (the publisher's own .voice-cache and .work, which the site
// would not serve anyway). The index goes last, so it never names an archive that has not arrived.
// Nothing is deleted on the server: an archive withdrawn here stays there, unlisted, until removed by hand.
//
// On the server the catalog is a folder (compose.yml mounts it into the site), which the running site reads at
// once, with no restart. The account that copies must be allowed to write there.
//
// The server is an ssh alias, `tyrmain` unless DEPLOY_HOST says otherwise, and the folder is
// /data/tyr/prod/positiverate/data/catalog unless CATALOG_DIR says otherwise.
import { spawnSync } from 'node:child_process';
import { existsSync, readdirSync } from 'node:fs';
import { resolve } from 'node:path';

const host = process.env.DEPLOY_HOST ?? 'tyrmain';
const catalog = process.env.CATALOG_DIR ?? '/data/tyr/prod/positiverate/data/catalog';
const index = 'index.json';

/** Wraps text in single quotes for a shell, so that it arrives as one argument. */
const quote = (text) => `'${text.replaceAll("'", "'\\''")}'`;

const [given] = process.argv.slice(2);
if (!given) {
  console.error('Usage: node site/catalog-up.mjs <catalog folder>');
  process.exit(2);
}
const folder = resolve(given);
if (!existsSync(resolve(folder, index))) {
  console.error(`${folder} is not a catalog: it has no ${index}.`);
  process.exit(2);
}

const names = readdirSync(folder).filter((name) => !name.startsWith('.') && name !== index);
names.push(index);

// Readable by all, whoever published: the site runs as another user and only reads.
const pack = `tar czf - -C ${quote(folder)} --mode=a+rX,go-w --exclude='.*' -- ` + names.map(quote).join(' ');
const unpack = `tar xzf - --no-same-owner -C ${quote(catalog)}`;

console.log(`Copying ${names.length} files of ${folder} to the catalog on ${host}`);
const copied = spawnSync('sh', ['-c', `${pack} | ssh ${host} ${quote(unpack)}`], { stdio: 'inherit' });
if (copied.status !== 0) {
  console.error('\nThe catalog was not copied.');
  process.exit(copied.status ?? 1);
}
console.log('Copied. The site serves it under /catalog/ at once.');
