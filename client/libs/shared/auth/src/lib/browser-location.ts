import { DOCUMENT, Injectable, inject } from '@angular/core';

/** Leaves the app for another page, such as the Keycloak login. */
@Injectable({ providedIn: 'root' })
export class BrowserLocation {
  private document = inject(DOCUMENT);

  open(url: string): void {
    this.document.location.assign(url);
  }
}
