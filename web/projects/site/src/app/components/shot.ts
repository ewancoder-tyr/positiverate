import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Every picture is a real page of the school, taken from a temporary school fed with recorded flights,
 * except `overlay-sim`, a screenshot of the sim with the overlay over it. The caption is the component's content.
 */
@Component({
  selector: 'app-shot',
  template: `
    <figure>
      <img [src]="'shots/' + name() + '.webp'" [alt]="alt()" [width]="width()" [height]="height()" [attr.loading]="eager() ? null : 'lazy'" decoding="async" />
      <figcaption>
        <ng-content />
        @if (map()) {
          <span class="credit">
            Map: © OpenStreetMap contributors. Aerial photographs: USDA, USGS The National Map: Orthoimagery. Elevation: Tilezen and its sources.
          </span>
        }
      </figcaption>
    </figure>
  `,
  styleUrl: './shot.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Shot {
  /** The file in `public/shots`, without `.webp`. */
  readonly name = input.required<string>();
  readonly alt = input.required<string>();
  /** In pixels, so the page does not jump when the picture arrives. */
  readonly width = input.required<number>();
  readonly height = input.required<number>();
  /** The picture shows the replay's map, so the credits it owes are added to the caption. */
  readonly map = input(false);
  /** For the first picture of a page, which is not held back until it is scrolled to. */
  readonly eager = input(false);
}
