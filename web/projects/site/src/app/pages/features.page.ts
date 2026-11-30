import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Shot } from '../components/shot';

/** Nothing planned is on this page. */
@Component({
  selector: 'app-features-page',
  imports: [RouterLink, Shot],
  templateUrl: './features.page.html',
  styleUrl: './features.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeaturesPage {}
