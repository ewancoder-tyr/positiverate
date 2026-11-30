import { Component, inject } from '@angular/core';
import { PageBlocks } from '../components/page-blocks';
import { SyllabusService } from '../syllabus.service';

@Component({
  selector: 'app-reference',
  styleUrl: './reference.page.scss',
  imports: [PageBlocks],
  template: `
    @if (page; as p) {
      <header class="page-head">
        <h1>{{ p.title }}</h1>
        @if (p.lede) { <p class="lede">{{ p.lede }}</p> }
      </header>
      <app-page-blocks [blocks]="p.blocks" />
    } @else {
      <p class="empty">Unable: this course has no reference page.</p>
    }
  `,
})
export class ReferencePage {
  protected readonly page = inject(SyllabusService).reference;
}
