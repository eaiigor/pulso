import { Component, ElementRef, effect, input, output, viewChild } from '@angular/core';

/**
 * Janela (modal) usando o <dialog> nativo do navegador: já resolve foco, tecla Esc e fundo escurecido.
 * A animação de abrir/fechar fica no styles.scss (seção Janela).
 */
@Component({
  selector: 'app-janela',
  template: `
    <dialog #dialogo class="janela" (close)="fechar.emit()" (click)="cliqueFora($event)">
      <div class="janela__caixa">
        <header class="janela__topo">
          <h2>{{ titulo() }}</h2>
          <button class="btn-icone" type="button" aria-label="Fechar" (click)="fechar.emit()">
            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18" /></svg>
          </button>
        </header>
        <ng-content />
      </div>
    </dialog>
  `,
})
export class Janela {
  readonly titulo = input.required<string>();
  readonly aberta = input(false);
  readonly fechar = output<void>();

  private readonly dialogo = viewChild.required<ElementRef<HTMLDialogElement>>('dialogo');

  constructor() {
    effect(() => {
      const d = this.dialogo().nativeElement;
      if (this.aberta() && !d.open) d.showModal();
      if (!this.aberta() && d.open) d.close();
    });
  }

  // Clicar no fundo escurecido (fora da caixa) fecha a janela.
  protected cliqueFora(evento: MouseEvent): void {
    if (evento.target === this.dialogo().nativeElement) this.fechar.emit();
  }
}
