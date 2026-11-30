import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PAGES } from '../pages';

@Component({
  selector: 'app-site-footer',
  imports: [RouterLink],
  template: `
    <footer>
      <div class="foot-inner">
        <nav aria-label="Pages">
          @for (page of pages; track page.path) {
            <a [routerLink]="'/' + page.path">{{ page.label }}</a>
          }
        </nav>
        <p>
          Positive Rate is free, under the MIT licence. It is practice in a flight simulator: it is not approved flight
          training, no time flown in it counts toward a pilot certificate, and it is no substitute for a certificated flight instructor.
        </p>
        <p>
          An independent project, not affiliated with or endorsed by Laminar Research or any other company or project named on this
          site. X-Plane is a trademark of Laminar Research; Cessna is a trademark of Textron Aviation. The rest is on
          <a class="text" routerLink="/limits">Limits and credits</a>.
        </p>
      </div>
    </footer>
  `,
  styleUrl: './site-footer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SiteFooter {
  protected readonly pages = PAGES;
}
