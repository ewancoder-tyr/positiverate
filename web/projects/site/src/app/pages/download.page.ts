import { ChangeDetectionStrategy, Component } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { CHANGELOG } from '../changelog';
import { RELEASE } from '../release';
import { Download } from '../release-types';

/** The files are served under /downloads/, where the deployment mirrors them from the published release (site/downloads). */
@Component({
  selector: 'app-download-page',
  imports: [NgTemplateOutlet, RouterLink],
  templateUrl: './download.page.html',
  styleUrl: './download.page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DownloadPage {
  protected readonly release = RELEASE;
  protected readonly changelog = CHANGELOG;

  /** Null when the release has only the school alone. */
  protected readonly withCourse = this.release?.downloads.find((d) => d.courses.length)?.courses.join(' and ') ?? null;

  protected readonly systems: { id: Download['system']; name: string }[] = [
    { id: 'linux', name: 'Linux' },
    { id: 'windows', name: 'Windows' },
    { id: 'macos', name: 'macOS' },
  ];

  /** Under its own heading only when the release also has a download with a course. */
  protected readonly alone = this.withCourse ? (this.release?.downloads.filter((d) => !d.courses.length) ?? []) : [];

  /** Those with the course, or all of them when none comes with a course. */
  protected main(system: Download['system']): Download[] {
    return (this.release?.downloads ?? []).filter((d) => d.system === system && (!this.withCourse || d.courses.length));
  }

  protected address(file: string): string {
    return `/downloads/${file}`;
  }

  protected megabytes(bytes: number): string {
    return `${Math.round(bytes / (1024 * 1024))} MB`;
  }
}
