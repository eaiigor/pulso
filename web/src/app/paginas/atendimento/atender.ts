import { Component, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, mensagemDeErro } from '../../core/api';
import { Avisos } from '../../core/avisos';
import { Agendamento, Finalizado } from '../../core/modelos';
import { Janela } from '../../layout/janela';

/** Janela do atendimento: o profissional escreve a anotação e finaliza (gera a guia TISS se for convênio). */
@Component({
  selector: 'app-atender',
  imports: [FormsModule, Janela],
  template: `
    <app-janela [titulo]="'Atendimento · ' + (consulta()?.paciente ?? '')" [aberta]="consulta() !== null" (fechar)="fechar.emit()">
      @if (consulta(); as c) {
        <dl class="detalhes">
          <div><dt>Paciente</dt><dd>{{ c.paciente }}</dd></div>
          <div><dt>Convênio</dt><dd>{{ c.convenio }}</dd></div>
          <div><dt>Horário marcado</dt><dd>{{ c.hora }}</dd></div>
          <div><dt>Profissional</dt><dd>{{ c.profissional }}</dd></div>
          @if (c.observacao) {
            <div class="detalhes__largo"><dt>Observação da recepção</dt><dd>{{ c.observacao }}</dd></div>
          }
        </dl>

        <label class="campo">
          <span>Anotação do atendimento</span>
          <textarea
            name="anotacao"
            rows="6"
            maxlength="4000"
            placeholder="Queixa, conduta, orientações..."
            [(ngModel)]="anotacao"
          ></textarea>
          <small class="texto-apagado">Depois de finalizar, a anotação não pode mais ser alterada.</small>
        </label>

        @if (erro()) {
          <p class="erro" role="alert">{{ erro() }}</p>
        }

        <div class="janela__acoes">
          <button class="btn btn--fantasma" type="button" (click)="fechar.emit()">Voltar</button>
          <button class="btn btn--cheio" type="button" [disabled]="salvando() || !anotacao.trim()" (click)="finalizar()">
            {{ salvando() ? 'Finalizando...' : 'Finalizar atendimento' }}
          </button>
        </div>
      }
    </app-janela>
  `,
})
export class Atender {
  private readonly api = inject(Api);
  private readonly avisos = inject(Avisos);

  readonly consulta = input<Agendamento | null>(null);
  readonly fechar = output<void>();
  readonly finalizado = output<void>();

  protected anotacao = '';
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');

  constructor() {
    effect(() => {
      if (!this.consulta()) return;
      untracked(() => {
        this.anotacao = '';
        this.erro.set('');
      });
    });
  }

  protected async finalizar(): Promise<void> {
    this.salvando.set(true);
    this.erro.set('');
    try {
      const r = await this.api.post<Finalizado>(`/agenda/${this.consulta()!.id}/finalizar`, { anotacao: this.anotacao });
      this.avisos.ok(
        r.numeroGuia ? `Atendimento finalizado. Guia TISS nº ${r.numeroGuia} gerada.` : 'Atendimento finalizado (particular, sem guia).',
      );
      this.finalizado.emit();
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
