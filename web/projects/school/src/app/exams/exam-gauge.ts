import { Component, computed, input } from '@angular/core';

const CX = 100;
const CY = 100;
const ARC = 80;

/** Where a share of 0 to 100 sits on the dial, which sweeps from the left over the top to the right. */
export function dialPoint(percent: number, radius: number): [number, number] {
  const angle = Math.PI * (1 - Math.min(Math.max(percent, 0), 100) / 100);
  return [CX + radius * Math.cos(angle), CY - radius * Math.sin(angle)];
}

export function dialArc(from: number, to: number, radius = ARC): string {
  const [x1, y1] = dialPoint(from, radius);
  const [x2, y2] = dialPoint(to, radius);
  return `M ${x1.toFixed(2)} ${y1.toFixed(2)} A ${radius} ${radius} 0 0 1 ${x2.toFixed(2)} ${y2.toFixed(2)}`;
}

/** A dial from 0 to 100 with a red arc below the pass mark and a green arc from it, as an airspeed indicator marks its ranges. */
@Component({
  selector: 'app-exam-gauge',
  styleUrl: './exam-gauge.scss',
  template: `
    <svg viewBox="0 0 200 112" role="img" [attr.aria-label]="'Score ' + percent() + ' percent. Pass mark ' + passPercent() + ' percent.'">
      <path class="below" [attr.d]="arcs().below" />
      <path class="above" [attr.d]="arcs().above" />
      @for (t of ticks; track t.at) {
        <line class="tick" [class.major]="t.major" [attr.x1]="t.x1" [attr.y1]="t.y1" [attr.x2]="t.x2" [attr.y2]="t.y2" />
      }
      <line class="mark" [attr.x1]="mark().x1" [attr.y1]="mark().y1" [attr.x2]="mark().x2" [attr.y2]="mark().y2" />
      <text class="label" [attr.x]="mark().tx" [attr.y]="mark().ty" text-anchor="middle">{{ passPercent() }}</text>
      <line class="needle" [class.passed]="percent() >= passPercent()" x1="100" y1="100" [attr.x2]="needle()[0]" [attr.y2]="needle()[1]" />
      <circle class="hub" cx="100" cy="100" r="5" />
    </svg>
  `,
})
export class ExamGauge {
  readonly percent = input.required<number>();
  readonly passPercent = input.required<number>();

  protected readonly ticks = Array.from({ length: 11 }, (_, i) => {
    const [x1, y1] = dialPoint(i * 10, i % 5 === 0 ? 62 : 66);
    const [x2, y2] = dialPoint(i * 10, 72);
    return { at: i, major: i % 5 === 0, x1, y1, x2, y2 };
  });
  protected readonly arcs = computed(() => ({ below: dialArc(0, this.passPercent()), above: dialArc(this.passPercent(), 100) }));
  protected readonly needle = computed(() => dialPoint(this.percent(), 68));
  protected readonly mark = computed(() => {
    const [x1, y1] = dialPoint(this.passPercent(), 72);
    const [x2, y2] = dialPoint(this.passPercent(), 88);
    const [tx, ty] = dialPoint(this.passPercent(), 98);
    return { x1, y1, x2, y2, tx, ty: ty + 3 };
  });
}
