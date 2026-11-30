import { Component, inject, input } from '@angular/core';
import { SyllabusService } from '../syllabus.service';
import { PageBlock } from '../api/contracts';

/** Marks on the speed tape are spread over this many rows, so neighbors don't collide. */
const MARK_ROWS = 3;

/**
 * The course writes the content and the structure; the look is the school's.
 * Text is shown as text and never run, and a picture is one of the course's files.
 */
@Component({
  selector: 'app-page-blocks',
  styleUrl: './page-blocks.scss',
  template: `
    @for (b of blocks(); track $index) {
      <section [class.panel]="panels()" [class]="'block-' + b.type">
        @if (b.title && titles()) { <h2>{{ b.title }}</h2> }
        @switch (b.type) {
          @case ('text') {
            @if (b.text) { <p>{{ b.text }}</p> }
            @if (b.items?.length) { <ul class="plain">@for (item of b.items; track item) { <li>{{ item }}</li> }</ul> }
          }
          @case ('table') {
            @if (b.note) { <p class="muted small">{{ b.note }}</p> }
            <div class="table-scroll">
              <table>
                <thead><tr>@for (c of b.columns; track c) { <th>{{ c }}</th> }</tr></thead>
                <tbody>
                  @for (row of b.rows; track $index) {
                    <tr>@for (cell of row; track $index; let first = $first) { @if (first) { <th scope="row">{{ cell }}</th> } @else { <td>{{ cell }}</td> } }</tr>
                  }
                </tbody>
              </table>
            </div>
          }
          @case ('image') {
            <figure>
              <img [src]="picture(b.src!)" [alt]="b.alt" loading="lazy" />
              @if (b.caption) { <figcaption class="muted small">{{ b.caption }}</figcaption> }
            </figure>
          }
          @case ('annotated-image') {
            <div class="annotated-scroll" tabindex="0">
              <svg [attr.viewBox]="'0 0 ' + b.width + ' ' + b.height" role="img" [attr.aria-label]="b.alt">
                <image [attr.href]="picture(b.src!)" x="0" y="0" [attr.width]="b.width" [attr.height]="b.height" />
                @for (p of b.points; track $index) {
                  <circle class="point" [attr.cx]="p.x" [attr.cy]="p.y" r="7" />
                  <text class="point-title" [attr.x]="p.labelX" [attr.y]="p.labelY">{{ p.title }}</text>
                  @for (line of p.lines; track $index; let i = $index) {
                    <text class="point-text" [attr.x]="p.labelX" [attr.y]="p.labelY + 18 + i * 17">{{ line }}</text>
                  }
                }
              </svg>
            </div>
          }
          @case ('speed-tape') {
            @if (b.tape; as t) {
              <div class="tape-scroll" tabindex="0" role="img" [attr.aria-label]="tapeLabel(b)">
                <div class="tape">
                  @for (m of t.marks; track m.label) {
                    <span class="mark" [style.left.%]="pos(b, m.knots)" [style.--row]="$index % markRows">
                      <b>{{ m.label }}</b><span class="mono">{{ m.knots }}</span>
                    </span>
                  }
                  <div class="bands">
                    @for (a of t.arcs; track a.label) {
                      <span [class]="'band ' + a.tone" [style.left.%]="pos(b, a.from)" [style.width.%]="pos(b, a.to) - pos(b, a.from)"></span>
                    }
                    <span class="redline" [style.left.%]="pos(b, t.neverExceed)"></span>
                  </div>
                </div>
              </div>
              <ul class="legend small">
                @for (a of t.arcs; track a.label) {
                  <li><i [class]="a.tone"></i>{{ a.label }} <span class="mono muted">{{ a.from }}–{{ a.to }}</span></li>
                }
              </ul>
            }
          }
          @case ('figures') {
            <div class="table-scroll">
              <table>
                <thead><tr><th>What</th><th>Value</th><th>Notes</th></tr></thead>
                <tbody>
                  @for (n of b.figures; track n.id) {
                    <tr>
                      <th scope="row">{{ n.label }}</th>
                      <td class="mono">{{ n.value }}</td>
                      <td>
                        {{ n.note }}
                        @if (n.source) { <span class="source">{{ n.source }}</span> }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        }
      </section>
    }
  `,
})
export class PageBlocks {
  private readonly syllabus = inject(SyllabusService);
  readonly blocks = input.required<PageBlock[]>();
  /** Each block is a panel of its own, as on a page made only of blocks. Off, a block sits in whatever holds it. */
  readonly panels = input(true);
  /** Whether a block's own title is shown. Off where the place that shows the block gives it a heading. */
  readonly titles = input(true);
  protected readonly markRows = MARK_ROWS;

  protected readonly picture = (name: string) => this.syllabus.picture(name);

  /** Where a speed sits along the tape, in percent of its length. */
  protected pos(block: PageBlock, knots: number): number {
    const { min, max } = block.tape!;
    return ((knots - min) / (max - min)) * 100;
  }

  protected tapeLabel(block: PageBlock): string {
    const tape = block.tape!;
    return `Airspeed indicator bands: ${tape.arcs.map((a) => `${a.label.toLowerCase()} ${a.from} to ${a.to} knots`).join(', ')}, red line at ${tape.neverExceed}.`;
  }
}
