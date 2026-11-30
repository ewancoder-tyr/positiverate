import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PageContents, Topic } from '../components/page-contents';

/** What must stay on this page is listed in `.claude/rules/site.md`. */
@Component({
  selector: 'app-limits-page',
  imports: [PageContents, RouterLink],
  templateUrl: './limits.page.html',
  styleUrl: './limits.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LimitsPage {
  protected readonly topics: Topic[] = [
    { id: 'training', label: 'Not approved training' },
    { id: 'runways', label: 'Airports and runways' },
    { id: 'replay', label: 'The replay’s map' },
    { id: 'internet', label: 'What goes over the internet' },
    { id: 'courses', label: 'Other people’s courses' },
    { id: 'voice', label: 'Voices' },
    { id: 'untested', label: 'Not tested yet' },
    { id: 'licences', label: 'Licences' },
    { id: 'credits', label: 'Credits' },
    { id: 'names', label: 'Names' },
  ];
}
