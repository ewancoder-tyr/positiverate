import { Component } from '@angular/core';

/** The mark beside the name of a course whose manifest says `unfinished`: not reviewed, not tested. */
@Component({
  selector: 'app-wip-mark',
  styleUrl: './wip-mark.scss',
  host: { role: 'img', 'aria-label': 'Unfinished course', title: 'Unfinished: this course has not been reviewed or tested.' },
  template: `WIP`,
})
export class WipMark {}
