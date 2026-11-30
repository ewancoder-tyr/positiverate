// The student's progress and preferences are kept by the server. These tools must never change a real student's,
// so each page they open is given a pretend student: requests for /api/student, and the done ticks of a course's lessons, are answered here and never reach the server.
const AT = '2026-11-01T10:00:00.000Z';

// The pretend student takes the school's own course, whichever one is being taken: the list of courses is passed through with that one marked.
export async function pretendStudent(page, { done = [], preferences = {}, course = 'positive-rate-ppl' } = {}) {
  let state = { course, done: Object.fromEntries(done.map((id) => [id, AT])), preferences: { ...preferences, activeCourse: course } };
  let courses;
  await page.setRequestInterception(true);
  page.on('request', (request) => {
    const path = new URL(request.url()).pathname;
    if (path === '/api/courses') {
      courses ??= fetch(request.url()).then((r) => r.json());
      return void courses.then((list) => request.respond({ status: 200, contentType: 'application/json', body: JSON.stringify({ ...list, active: course }) }));
    }
    const tick = /^\/api\/courses\/[^/]+\/lessons\//.test(path);
    if (!path.startsWith('/api/student') && !tick) return void request.continue();

    if (request.method() === 'PUT') {
      const body = JSON.parse(request.postData() ?? '{}');
      if (path.endsWith('/preferences')) {
        state = { ...state, preferences: { ...body, activeCourse: course } };
      } else {
        const id = decodeURIComponent(path.split('/').pop());
        const next = { ...state.done };
        if (body.done) next[id] ??= body.at ?? AT;
        else delete next[id];
        state = { ...state, done: next };
      }
    }
    void request.respond({ status: 200, contentType: 'application/json', body: JSON.stringify(state) });
  });
}
