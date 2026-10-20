import { Component, Injectable, inject, signal } from '@angular/core';

interface Aviso {
  id: number;
  texto: string;
  tipo: 'ok' | 'erro';
}

/** Avisos rápidos (toasts) que aparecem no canto e somem sozinhos. */
@Injectable({ providedIn: 'root' })
export class Avisos {
  readonly lista = signal<Aviso[]>([]);
  private proximoId = 0;

  ok(texto: string): void {
    this.mostrar(texto, 'ok');
  }

  erro(texto: string): void {
    this.mostrar(texto, 'erro');
  }

  fechar(id: number): void {
    this.lista.update((avisos) => avisos.filter((a) => a.id !== id));
  }

  private mostrar(texto: string, tipo: Aviso['tipo']): void {
    const id = this.proximoId++;
    this.lista.update((avisos) => [...avisos, { id, texto, tipo }]);
    setTimeout(() => this.fechar(id), 3500);
  }
}

@Component({
  selector: 'app-avisos',
  template: `
    <div class="avisos" aria-live="polite">
      @for (aviso of avisos.lista(); track aviso.id) {
        <div
          class="aviso-toast"
          [class.aviso-toast--erro]="aviso.tipo === 'erro'"
          animate.enter="toast-entra"
          animate.leave="toast-sai"
          (click)="avisos.fechar(aviso.id)"
        >
          {{ aviso.texto }}
        </div>
      }
    </div>
  `,
})
export class AvisosComponent {
  protected readonly avisos = inject(Avisos);
}
