import { Component } from '@angular/core';

/** Marca do Pulso: um batimento dentro do quadrado verde. */
@Component({
  selector: 'app-logo',
  template: `
    <svg viewBox="0 0 32 32" aria-hidden="true">
      <rect width="32" height="32" rx="9" fill="var(--accent)" />
      <path
        d="M5 17h6l2-5 3 10 3-8 1.5 3H27"
        fill="none"
        stroke="var(--accent-ink)"
        stroke-width="2.4"
        stroke-linecap="round"
        stroke-linejoin="round"
      />
    </svg>
  `,
  styles: `
    :host { display: inline-flex; width: 1.75rem; height: 1.75rem; }
    svg { width: 100%; height: 100%; }
  `,
})
export class Logo {}
