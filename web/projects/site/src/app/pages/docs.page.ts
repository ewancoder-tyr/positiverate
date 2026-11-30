import { ChangeDetectionStrategy, Component } from '@angular/core';
import { PageContents, Topic } from '../components/page-contents';

/** Changes with `packaging/README.txt` and `docs/`: what they say about using the school is said here too. */
@Component({
  selector: 'app-docs-page',
  imports: [PageContents],
  templateUrl: './docs.page.html',
  styleUrl: './docs.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocsPage {
  protected readonly topics: Topic[] = [
    { id: 'install', label: 'Install and start' },
    { id: 'xplane', label: 'Connect X-Plane' },
    { id: 'first-lesson', label: 'Fly a first lesson' },
    { id: 'debrief', label: 'Read a debrief' },
    { id: 'courses', label: 'Courses' },
    { id: 'devices', label: 'Other devices' },
    { id: 'data', label: 'Your data, and updating' },
    { id: 'settings', label: 'Settings' },
    { id: 'trouble', label: 'Troubleshooting' },
  ];
}
