import { Component, computed, inject, input } from '@angular/core';
import { CatalogService, downloadSize } from '../catalog.service';
import { ControlService } from '../control.service';

/** What the catalog has of an installed course, on its card. Shows nothing when the catalog can't be read. */
@Component({
  selector: 'app-course-catalog-state',
  styleUrl: './course-catalog-state.scss',
  template: `
    @if (shop.catalog()?.state === 'ok') {
      @if (entry(); as e) {
        @switch (e.state) {
          @case ('update') {
            <span class="tag update">Version {{ e.version }} available</span>
            <button type="button" class="ghost" [disabled]="control.readOnly() || !!shop.downloading()" (click)="shop.download(e)">{{ shop.downloading() === e.id ? 'Downloading…' : 'Update' }}</button>
            <span class="size">{{ size() }}</span>
          }
          @case ('twice') {
            <span class="tag update">Version {{ e.version }} available</span>
            <span class="small">Remove one of the two copies, then update.</span>
          }
          @default {
            <span class="tag current">From the catalog · up to date</span>
          }
        }
        @if (e.laterVersion) { <span class="muted small">Version {{ e.laterVersion }} needs a newer school.</span> }
        @if (shop.problem()?.id === e.id) { <p class="problem" role="alert">{{ shop.problem()!.text }}</p> }
      } @else {
        <span class="tag">Not in the catalog</span>
      }
    }
  `,
})
export class CourseCatalogState {
  protected readonly shop = inject(CatalogService);
  protected readonly control = inject(ControlService);

  readonly course = input.required<string>();

  protected readonly entry = computed(() => this.shop.entry(this.course()));
  protected readonly size = computed(() => downloadSize(this.entry()?.size ?? 0));
}
