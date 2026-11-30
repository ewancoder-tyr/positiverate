import { Component, input } from '@angular/core';
import { TOP_LEVEL } from '../mastery';

/** Drawn for the left wing and mirrored for the right. */
const FEATHERS = [
  { y: -14, reach: 84, rise: 12 },
  { y: -5, reach: 70, rise: 10 },
  { y: 4, reach: 55, rise: 8 },
  { y: 13, reach: 38, rise: 6 },
];

/**
 * Pilot's wings either side of a roundel, with one star per mastery level. The stars are green like a lesson's ladder, and amber when every lesson is flawless.
 * Drawn, not a picture, so it is sharp at any size and prints in ink.
 */
@Component({
  selector: 'app-course-seal',
  host: { '[class.captain]': 'captain()' },
  styleUrl: './course-seal.scss',
  template: `
    <svg viewBox="-130 -62 260 112" role="img" [attr.aria-label]="label()">
      <g class="wing">
        @for (f of feathers; track f.y) { <path [attr.d]="feather(f)" /> }
      </g>
      <g class="wing" transform="scale(-1 1)">
        @for (f of feathers; track f.y) { <path [attr.d]="feather(f)" /> }
      </g>
      <circle class="ring" r="34" />
      <circle class="inner" r="27" />
      <path class="plane" d="M0,-19 C2.2,-19 2.6,-15 2.6,-11 L2.6,-6 L20,-4 L20,0 L2.6,0.5 L1.9,11 L8,13.5 L8,16 L0,15 L-8,16 L-8,13.5 L-1.9,11 L-2.6,0.5 L-20,0 L-20,-4 L-2.6,-6 L-2.6,-11 C-2.6,-15 -2.2,-19 0,-19 Z" />
      @if (stars() !== null) {
        @for (n of steps; track n) {
          <path class="star" [class.on]="n <= (stars() ?? 0)" [attr.transform]="starAt(n)" d="M0,-5 L1.5,-1.6 L5,-1.5 L2.3,0.9 L3.1,4.5 L0,2.5 L-3.1,4.5 L-2.3,0.9 L-5,-1.5 L-1.5,-1.6 Z" />
        }
      }
    </svg>
  `,
})
export class CourseSeal {
  /** One star per mastery level. Null draws no stars, as when the student has hidden the levels. */
  readonly stars = input<number | null>(null);
  readonly captain = input(false);
  readonly label = input('Course completed');

  protected readonly feathers = FEATHERS;
  protected readonly steps = Array.from({ length: TOP_LEVEL }, (_, i) => i + 1);

  /** One feather of the left wing: from the roundel's edge out and up to a rounded tip, and back a little lower. */
  protected feather(f: (typeof FEATHERS)[number]): string {
    const root = -32;
    const tip = root - f.reach;
    return `M${root},${f.y - 4} L${tip},${f.y - f.rise - 4} Q${tip - 7},${f.y - f.rise + 1} ${tip + 3},${f.y - f.rise + 5} L${root},${f.y + 6} Z`;
  }

  /** The stars stand in an arc over the roundel. */
  protected starAt(n: number): string {
    const angle = ((n - (TOP_LEVEL + 1) / 2) * 24 * Math.PI) / 180;
    return `translate(${(46 * Math.sin(angle)).toFixed(1)} ${(-46 * Math.cos(angle)).toFixed(1)})`;
  }
}
