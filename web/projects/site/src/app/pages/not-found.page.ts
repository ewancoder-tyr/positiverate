import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found-page',
  imports: [RouterLink],
  template: `
    <div class="empty">
      <span class="eyebrow">404</span>
      <h1>Unable: no such page</h1>
      <p class="lede">The address you asked for is not on this site.</p>
      <p><a routerLink="/">Back to the front page</a></p>
    </div>
  `,
  styleUrl: './not-found.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotFoundPage {}
