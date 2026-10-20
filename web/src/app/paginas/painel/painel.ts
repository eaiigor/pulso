import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { Api } from '../../core/api';
import { Painel as PainelDados } from '../../core/modelos';
import { TempoReal } from '../../core/tempo-real';
import { Logo } from '../../layout/logo';

/**
 * Painel de chamada para a TV da recepção. Abre sem login e atualiza sozinho.
 * Mostra só o nome curto do paciente (ex.: "Beatriz A.") e a sala.
 */
@Component({
  selector: 'app-painel',
  imports: [DatePipe, Logo],
  templateUrl: './painel.html',
  styleUrl: './painel.scss',
})
export class Painel {
  private readonly api = inject(Api);
  protected readonly tempoReal = inject(TempoReal);

  protected readonly dados = signal<PainelDados>({ atual: null, anteriores: [] });
  protected readonly agora = signal(new Date());
  /** Muda a cada chamada nova, para reiniciar a animação de destaque. */
  protected readonly destaque = signal(0);

  constructor() {
    const destruir = inject(DestroyRef);
    const relogio = setInterval(() => this.agora.set(new Date()), 1000);
    const pararDeOuvir = this.tempoReal.aoChamar(async () => {
      await this.carregar();
      this.destaque.update((n) => n + 1);
    });
    destruir.onDestroy(() => {
      clearInterval(relogio);
      pararDeOuvir();
    });

    this.carregar();
  }

  private async carregar(): Promise<void> {
    try {
      this.dados.set(await this.api.get<PainelDados>('/painel'));
    } catch {
      // Sem conexão: mantém o que já está na tela e tenta na próxima chamada.
    }
  }
}
