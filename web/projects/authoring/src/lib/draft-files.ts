import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DraftFile, KindParameter } from './contracts';
import { isCourseId } from './course-id';

interface Group {
  /** As the engine names it: `lessons/*.json`. */
  readonly kind: string;
  readonly title: string;
  readonly files: DraftFile[];
}

/** The course's files by kind, each a link to its editor, with a way to start each one that is missing. */
@Component({
  selector: 'app-draft-files',
  styleUrl: './draft-files.scss',
  imports: [RouterLink],
  template: `
    <div class="group">
      <h3>The course</h3>
      <ul>
        @for (f of single(); track f.path) { <li><a class="mono" routerLink="file" [queryParams]="{ path: f.path }">{{ f.path }}</a></li> }
        @for (k of missing(); track k.name) { <li><a class="mono muted" routerLink="file" [queryParams]="{ path: k.name, new: k.name }">+ {{ k.name }}</a></li> }
      </ul>
    </div>
    @for (g of groups(); track g.kind) {
      <div class="group">
        <h3>{{ g.title }} <span class="muted small">{{ g.files.length }}</span></h3>
        <ul>
          @for (f of g.files; track f.path) { <li><a class="mono" routerLink="file" [queryParams]="{ path: f.path }">{{ name(f.path) }}</a></li> }
        </ul>
        <span class="new">
          <input type="text" class="mono" spellcheck="false" maxlength="64" placeholder="name-of-a-new-one" #fresh (input)="typed.set(fresh.value)" />
          <a class="add small" [class.off]="!valid(fresh.value)" routerLink="file" [queryParams]="{ path: folder(g.kind) + fresh.value + '.json', new: g.kind }" (click)="valid(fresh.value) || $event.preventDefault()">Add</a>
        </span>
      </div>
    }
  `,
})
export class DraftFiles {
  readonly files = input.required<DraftFile[]>();
  /** From the engine's description. */
  readonly kinds = input.required<KindParameter[]>();

  protected readonly valid = isCourseId;
  /** Read by nothing: written so the links beside the fields follow the typing. */
  protected readonly typed = signal('');
  protected readonly single = computed(() => this.files().filter((f) => !f.kind.includes('*')));
  protected readonly missing = computed(() => this.kinds().filter((k) => !k.name.includes('*') && !this.files().some((f) => f.path === k.name)));
  protected readonly groups = computed<Group[]>(() =>
    this.kinds()
      .filter((k) => k.name.includes('*'))
      .map((k) => ({ kind: k.name, title: this.titleOf(k.name), files: this.files().filter((f) => f.kind === k.name) })),
  );

  protected folder(kind: string): string {
    return kind.replace(/\*\.json$/, '');
  }

  protected name(path: string): string {
    return path.replace(/^.*\//, '').replace(/\.json$/, '');
  }

  private titleOf(kind: string): string {
    const folder = this.folder(kind).replace(/\/$/, '');
    return folder.charAt(0).toUpperCase() + folder.slice(1);
  }
}
