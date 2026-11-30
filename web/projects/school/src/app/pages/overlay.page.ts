import { Component, effect, inject, input, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { titled } from 'ui';
import { FlyPipService } from '../fly-pip.service';
import { OverlayTab } from '../overlay-tab.service';

const TITLE = titled('Overlay');
const TITLE_ON = titled('● Overlay: keep this tab open');

/**
 * A tab whose only job is to hold the overlay. An overlay belongs to the page that started it and closes when that page
 * is reloaded or closed, so started here it outlives everything the student does in the school's other tabs.
 */
@Component({
  selector: 'app-overlay-page',
  styleUrl: './overlay.page.scss',
  template: `
    <p class="eyebrow">Overlay</p>
    @if (pip.on()) {
      <h1>The overlay is on. Keep this tab open.</h1>
      <p>Go back to the tab with your lesson and fly. The overlay follows the lesson you open there, then the exercise being recorded.</p>
      <ul>
        <li><b>Reload, close, or change any other tab</b> of the school: the overlay stays.</li>
        <li><b>Closing or reloading this tab</b> closes the overlay. The browser asks first.</li>
        <li>To stop, close the overlay, or press the button below.</li>
      </ul>
      <button type="button" class="ghost" (click)="pip.close()">Close the overlay</button>
    } @else {
      <h1>Keep the overlay through reloads</h1>
      <p>
        The overlay floats over the sim and shows the step being flown and its targets. A browser ties a floating picture to the page
        that started it, so one started from a lesson page closes when that page is reloaded or closed. Started here, it belongs to
        this tab, and the rest of the school can be reloaded, closed, or moved to another lesson without losing it.
      </p>
      <ol>
        <li>Press <b>Float the overlay</b>.</li>
        <li>Go back to the tab with your lesson.</li>
        <li>Leave this tab open in the background until you are done flying.</li>
      </ol>
      <button type="button" class="primary" (click)="float()">Float the overlay</button>
      @if (!pip.canAsk) { <p class="small muted">This browser doesn’t let a page float a video. The overlay appears in the corner of this tab: press the picture-in-picture button on it.</p> }
    }
    <p class="small muted">Run the sim windowed or borderless: nothing can float over an exclusive full screen.</p>
  `,
})
export class OverlayPage {
  /** The lesson the tab was opened from, shown until another tab opens a different one. */
  readonly id = input<string>();

  protected readonly pip = inject(FlyPipService);
  private readonly tabs = inject(OverlayTab);
  private readonly title = inject(Title);

  constructor() {
    effect(() => {
      const on = this.pip.on();
      untracked(() => {
        this.tabs.hold(on);
        this.title.setTitle(on ? TITLE_ON : TITLE);
      });
    });
    effect(() => {
      const lesson = this.tabs.lesson() ?? this.id();
      if (this.pip.on()) untracked(() => this.pip.show(lesson));
    });
    // Closing this tab by mistake would end the overlay mid-flight, so the browser asks first.
    effect((onCleanup) => {
      if (!this.pip.on()) return;
      const ask = (e: BeforeUnloadEvent) => e.preventDefault();
      addEventListener('beforeunload', ask);
      onCleanup(() => removeEventListener('beforeunload', ask));
    });
  }

  protected float(): void {
    void this.pip.open(this.tabs.lesson() ?? this.id());
  }
}
