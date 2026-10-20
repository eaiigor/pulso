import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Api, mensagemDeErro } from '../../core/api';
import { Avisos } from '../../core/avisos';
import { Guia } from '../../core/modelos';
import { Janela } from '../../layout/janela';

/** Guias TISS geradas ao finalizar os atendimentos de convênio. */
@Component({
  selector: 'app-faturamento',
  imports: [CurrencyPipe, DatePipe, Janela],
  templateUrl: './faturamento.html',
  styleUrl: './faturamento.scss',
})
export class Faturamento {
  private readonly api = inject(Api);
  private readonly avisos = inject(Avisos);

  protected readonly guias = signal<Guia[] | null>(null);
  protected readonly erro = signal('');
  protected readonly total = computed(() => (this.guias() ?? []).reduce((soma, g) => soma + g.valor, 0));

  // Janela com o XML de uma guia.
  protected readonly vendo = signal<Guia | null>(null);
  protected readonly xml = signal('');

  constructor() {
    this.api
      .get<Guia[]>('/guias')
      .then((g) => this.guias.set(g))
      .catch((e) => this.erro.set(mensagemDeErro(e)));
  }

  protected async verXml(g: Guia): Promise<void> {
    this.xml.set('');
    this.vendo.set(g);
    try {
      this.xml.set(await this.api.texto(`/guias/${g.id}/xml`));
    } catch (e) {
      this.avisos.erro(mensagemDeErro(e));
    }
  }

  protected async baixar(g: Guia): Promise<void> {
    try {
      await this.api.baixar(`/guias/${g.id}/xml`, `guia-tiss-${g.numero}.xml`);
    } catch (e) {
      this.avisos.erro(mensagemDeErro(e));
    }
  }
}
