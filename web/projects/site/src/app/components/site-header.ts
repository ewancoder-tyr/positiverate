import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { PAGES } from '../pages';

/** It looks like the school's top bar. */
@Component({
  selector: 'app-site-header',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <header class="topbar">
      <div class="topbar-inner">
        <a class="brand" routerLink="/">Positive <b>Rate</b></a>
        <nav aria-label="Main">
          @for (page of pages; track page.path) {
            <a [routerLink]="'/' + page.path" routerLinkActive="active" ariaCurrentWhenActive="page">{{ page.label }}</a>
          }
        </nav>
      </div>
    </header>
  `,
  styleUrl: './site-header.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SiteHeader {
  /** Every page but the front page, which the name leads to. */
  protected readonly pages = PAGES.filter((page) => page.path !== '');
}
