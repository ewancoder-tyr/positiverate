import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, afterNextRender, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

export interface Topic {
  id: string;
  label: string;
}

/**
 * The contents stay in view beside the sections and mark the one being read.
 * Each section is an element in the content whose id is a topic's.
 */
@Component({
  selector: 'app-page-contents',
  imports: [RouterLink],
  template: `
    <nav class="contents" aria-label="On this page">
      <span class="contents-label">On this page</span>
      @for (topic of topics(); track topic.id) {
        <a routerLink="." [fragment]="topic.id" [class.current]="current() === topic.id" [attr.aria-current]="current() === topic.id ? 'location' : null">
          {{ topic.label }}
        </a>
      }
    </nav>
    <div class="contents-body">
      <ng-content />
    </div>
  `,
  styleUrl: './page-contents.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PageContents {
  readonly topics = input.required<Topic[]>();

  /** The last section whose heading has passed under the bar at the head of the page. */
  protected readonly current = signal<string | null>(null);

  constructor() {
    const document = inject(DOCUMENT);
    const destroyRef = inject(DestroyRef);

    // In the browser only: the build that writes the static pages has no scrolling.
    afterNextRender(() => {
      const window = document.defaultView;
      if (!window) return;
      const follow = () => this.current.set(this.sectionAt(document, window));
      window.addEventListener('scroll', follow, { passive: true });
      window.addEventListener('resize', follow, { passive: true });
      destroyRef.onDestroy(() => {
        window.removeEventListener('scroll', follow);
        window.removeEventListener('resize', follow);
      });
      follow();
    });
  }

  private sectionAt(document: Document, window: Window): string | null {
    // At the foot of the page the last section is the one being read, however short it is.
    if (window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 2) {
      return this.topics().at(-1)?.id ?? null;
    }
    const line = window.innerHeight * 0.3;
    let found: string | null = null;
    for (const topic of this.topics()) {
      const top = document.getElementById(topic.id)?.getBoundingClientRect().top;
      if (top !== undefined && top <= line) found = topic.id;
    }
    return found;
  }
}
