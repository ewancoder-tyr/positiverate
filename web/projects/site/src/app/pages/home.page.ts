import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PlaneGlyph } from 'ui';
import { Shot } from '../components/shot';
import { RELEASE } from '../release';
import { TAGLINE } from '../site';

@Component({
  selector: 'app-home-page',
  imports: [RouterLink, PlaneGlyph, Shot],
  templateUrl: './home.page.html',
  styleUrl: './home.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomePage {
  protected readonly tagline = TAGLINE;
  protected readonly release = RELEASE;
}
