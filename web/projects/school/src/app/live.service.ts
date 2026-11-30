import { Injectable, computed, signal } from '@angular/core';
import { LiveState } from './api/contracts';

const RETRY_MS = 2000;

/**
 * The live state: the connection to the sim, the recording in progress, and the instructor's prompts.
 * The server pushes it on every change, and the connection is retried when it drops.
 */
@Injectable({ providedIn: 'root' })
export class LiveService {
  private readonly latest = signal<LiveState | null>(null);
  private readonly down = signal(false);
  private socket?: WebSocket;

  /** Null before the first state arrives. The first read opens the connection. */
  readonly state = computed(() => {
    this.connect();
    return this.latest();
  });

  readonly serverDown = this.down.asReadonly();

  /**
   * A WebSocket, not server-sent events: a browser allows a site only six of those at once across all its tabs,
   * and every open page listens, so a seventh tab would never load.
   */
  private connect(): void {
    if (this.socket || typeof WebSocket === 'undefined') return;

    const socket = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/api/live/stream`);
    this.socket = socket;
    socket.onmessage = (event) => {
      this.latest.set(JSON.parse(event.data as string) as LiveState);
      this.down.set(false);
    };
    // A closed socket stays closed, so a new one is tried until the server is back.
    socket.onclose = () => {
      this.down.set(true);
      setTimeout(() => {
        this.socket = undefined;
        this.connect();
      }, RETRY_MS);
    };
  }
}
