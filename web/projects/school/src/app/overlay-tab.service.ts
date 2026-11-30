import { Injectable, signal } from '@angular/core';

type Message = { kind: 'ask' } | { kind: 'holding'; on: boolean } | { kind: 'lesson'; id: string };

/**
 * What the school's tabs in one browser tell each other about the overlay: whether a tab is holding it,
 * and which lesson is open, so an overlay held by another tab shows the lesson the student is looking at.
 */
@Injectable({ providedIn: 'root' })
export class OverlayTab {
  /** Another tab is holding the overlay. A browser floats one at a time, so this tab must not start another. */
  readonly elsewhere = signal(false);
  /** The lesson last opened in another tab. */
  readonly lesson = signal<string | undefined>(undefined);

  private holding = false;
  private readonly channel = typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel('positiverate.overlay');

  constructor() {
    if (!this.channel) return;
    this.channel.onmessage = (e: MessageEvent<Message>) => this.take(e.data);
    // A tab that is closed or reloaded takes its overlay with it.
    addEventListener('pagehide', () => this.hold(false));
    this.send({ kind: 'ask' });
  }

  hold(on: boolean): void {
    if (this.holding === on) return;
    this.holding = on;
    this.send({ kind: 'holding', on });
  }

  viewing(id: string): void {
    this.send({ kind: 'lesson', id });
  }

  private take(message: Message): void {
    if (message.kind === 'ask') {
      if (this.holding) this.send({ kind: 'holding', on: true });
    } else if (message.kind === 'holding') {
      this.elsewhere.set(message.on);
    } else {
      this.lesson.set(message.id);
    }
  }

  private send(message: Message): void {
    this.channel?.postMessage(message);
  }
}
