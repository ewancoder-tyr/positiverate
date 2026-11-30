import text from '../../../../../CHANGELOG.md';

export interface ChangelogEntry {
  title: string;
  paragraphs: string[];
  items: string[];
}

/**
 * One "## " section per release, newest first, each with plain paragraphs and a list of "- " items.
 * "Unreleased" is not shown.
 */
export function readChangelog(markdown: string): ChangelogEntry[] {
  const entries: ChangelogEntry[] = [];
  let entry: ChangelogEntry | null = null;
  for (const line of markdown.split('\n').map((l) => l.trim())) {
    if (line.startsWith('## ')) {
      entry = { title: line.slice(3).trim(), paragraphs: [], items: [] };
      if (entry.title.toLowerCase() !== 'unreleased') entries.push(entry);
    } else if (!entry || !line) {
      continue;
    } else if (line.startsWith('- ')) {
      entry.items.push(line.slice(2));
    } else {
      entry.paragraphs.push(line);
    }
  }
  return entries;
}

export const CHANGELOG: ChangelogEntry[] = readChangelog(text);
