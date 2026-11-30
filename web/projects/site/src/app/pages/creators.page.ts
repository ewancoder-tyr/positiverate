import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PageContents, Topic } from '../components/page-contents';
import { Shot } from '../components/shot';

/** Everything about making courses is here and on no other page; the other pages speak to the pilot who flies them. */
@Component({
  selector: 'app-creators-page',
  imports: [PageContents, RouterLink, Shot],
  templateUrl: './creators.page.html',
  styleUrl: './creators.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CreatorsPage {
  protected readonly topics: Topic[] = [
    { id: 'make', label: 'Start a course' },
    { id: 'syllabus', label: 'Lay out the syllabus' },
    { id: 'edit', label: 'Edit a lesson' },
    { id: 'presets', label: 'Add a step from a preset' },
    { id: 'try', label: 'Fly it, and grade a flight again' },
    { id: 'publish', label: 'Publish and share' },
    { id: 'voice', label: 'Give a course a voice' },
    { id: 'folder', label: 'The files underneath' },
    { id: 'refused', label: 'A refused course' },
    { id: 'second-folder', label: 'A second courses folder' },
    { id: 'unfinished', label: 'An unfinished course' },
  ];
}
