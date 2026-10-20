import { Injectable, signal } from '@angular/core';

const CHAVE_TEMA = 'pulso.tema';

/** Tema claro/escuro. O index.html já aplica o tema salvo antes da tela aparecer. */
@Injectable({ providedIn: 'root' })
export class TemaService {
  readonly escuro = signal(document.documentElement.classList.contains('tema-escuro'));

  alternar(): void {
    const escuro = !this.escuro();
    this.escuro.set(escuro);
    document.documentElement.classList.toggle('tema-escuro', escuro);
    try {
      localStorage.setItem(CHAVE_TEMA, escuro ? 'escuro' : 'claro');
    } catch {
      // Sem localStorage: o tema vale só até fechar a página.
    }
  }
}
