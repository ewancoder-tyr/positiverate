import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { titled } from 'ui';
import { ADDRESS, INDEXABLE } from './site';

/** A route's `data` in app.routes.ts. */
export interface PageHead {
  description: string;
  /** False for a page never to be listed, whatever INDEXABLE says: the missing page. */
  listed?: boolean;
}

/** The build runs this too, so the static pages carry their head without JavaScript. */
@Injectable()
export class PageHeadStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly meta = inject(Meta);
  private readonly document = inject(DOCUMENT);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const name = this.buildTitle(snapshot);
    this.title.setTitle(name ? titled(name) : 'Positive Rate');

    let route = snapshot.root;
    while (route.firstChild) route = route.firstChild;
    const head = route.data as Partial<PageHead>;
    const listed = INDEXABLE && head.listed !== false;

    this.meta.updateTag({ name: 'description', content: head.description ?? '' });
    this.meta.updateTag({ name: 'robots', content: listed ? 'index, follow' : 'noindex' });
    this.canonical(listed ? ADDRESS + this.addressOf(route.routeConfig?.path ?? '') : null);
  }

  /** The host serves a page with a slash at the end. */
  private addressOf(path: string): string {
    return path ? `/${path}/` : '/';
  }

  private canonical(address: string | null): void {
    const head = this.document.head;
    let link = head.querySelector<HTMLLinkElement>('link[rel="canonical"]');
    if (!address) {
      link?.remove();
      return;
    }
    if (!link) {
      link = this.document.createElement('link');
      link.rel = 'canonical';
      head.appendChild(link);
    }
    link.href = address;
  }
}
