/** As the school checks it. */
const PLAIN = /^[a-z0-9]+(-[a-z0-9]+)*$/;
const LONGEST = 64;

export function isCourseId(id: string): boolean {
  return id.length <= LONGEST && PLAIN.test(id);
}

/** "My Course, 2nd" gives "my-course-2nd". */
export function idFromTitle(title: string): string {
  return title
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, LONGEST)
    .replace(/-+$/, '');
}
