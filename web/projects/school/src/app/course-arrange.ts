export type CourseSort = 'default' | 'name' | 'updated' | 'added';

export const COURSE_SORTS: { value: CourseSort; label: string }[] = [
  { value: 'default', label: 'Suggested' },
  { value: 'name', label: 'Name' },
  { value: 'updated', label: 'Recently updated' },
  { value: 'added', label: 'Newest' },
];

/** The dates are the catalog's: a course not in the catalog has none. */
export interface Arrangeable {
  title: string;
  updatedAt?: string;
  addedAt?: string;
}

/** Every word searched for is in the title, in any case and order. */
export function matches(title: string, query: string): boolean {
  const name = title.toLowerCase();
  return query.toLowerCase().split(/\s+/).filter(Boolean).every((word) => name.includes(word));
}

/**
 * 'default' keeps the order the items came in. By a date: the latest first, and items without one last, in the order they came in.
 */
export function arrange<T>(items: readonly T[], query: string, sort: CourseSort, of: (item: T) => Arrangeable): T[] {
  const found = items.filter((item) => matches(of(item).title, query));
  if (sort === 'default') return found;
  if (sort === 'name') return found.sort((a, b) => of(a).title.localeCompare(of(b).title));
  const time = (item: T) => {
    const date = sort === 'updated' ? of(item).updatedAt : of(item).addedAt;
    return date ? Date.parse(date) : -Infinity;
  };
  return found.sort((a, b) => time(b) - time(a));
}
