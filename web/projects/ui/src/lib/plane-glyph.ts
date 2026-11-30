import { Component } from '@angular/core';

/**
 * A high-wing trainer seen from above, nose to the right, in the color of the text around it.
 * It marks only the way forward: the button that opens or begins a lesson, the course route, the loading track.
 */
@Component({
  selector: 'app-plane-glyph',
  template: `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M23 12c0-1-1-1.5-2.5-1.5l-3-.1-1.3-8.8c-.1-.4-.3-.6-.7-.6h-1.2c-.4 0-.6.2-.6.6l-1.1 9-7 .5-1.2-4.7c-.1-.4-.3-.4-.5-.4H2.8c-.3 0-.5.2-.4.5l.3 4.8-1.1.3v.8l1.1.3-.3 4.8c-.1.3.1.5.4.5h1.1c.2 0 .4 0 .5-.4l1.2-4.7 7 .5 1.1 9c0 .4.2.6.6.6h1.2c.4 0 .6-.2.7-.6l1.3-8.8 3-.1c1.5 0 2.5-.5 2.5-1.5z" /></svg>`,
  styleUrl: './plane-glyph.scss',
})
export class PlaneGlyph {}
