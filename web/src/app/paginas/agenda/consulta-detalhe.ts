import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Api, mensagemDeErro } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Avisos } from '../../core/avisos';
import { hojeTexto, paraDate } from '../../core/datas';
import { Agendamento, Horario, NOMES_STATUS } from '../../core/modelos';
import { Janela } from '../../layout/janela';

type Modo = 'ver' | 'remarcar' | 'cancelar';

/** Janela da consulta marcada: mostra os dados e permite remarcar ou cancelar. */
@Component({
  selector: 'app-consulta-detalhe',
  imports: [DatePipe, Janela],
  templateUrl: './consulta-detalhe.html',
})
export class ConsultaDetalhe {
  private readonly api = inject(Api);
  private readonly avisos = inject(Avisos);
  protected readonly auth = inject(AuthService);
  protected readonly paraDate = paraDate;
  protected readonly nomesStatus = NOMES_STATUS;

  readonly consulta = input<Agendamento | null>(null);
  readonly fechar = output<void>();
  readonly alterada = output<void>();

  protected readonly modo = signal<Modo>('ver');
  protected readonly novaData = signal('');
  protected readonly livres = signal<Horario[]>([]);
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');

  constructor() {
    effect(() => {
      const c = this.consulta();
      untracked(() => {
        this.modo.set('ver');
        this.erro.set('');
        if (c) this.novaData.set(c.inicio.slice(0, 10));
      });
    });
  }

  /** Ainda não houve check-in e o horário não passou? Só então dá para remarcar ou cancelar. */
  protected podeMudar(): boolean {
    const c = this.consulta();
    return !!c && c.status === 'Marcado' && new Date(c.inicio) > new Date();
  }

  /** Check-in: só no dia da consulta e antes de o paciente chegar. */
  protected podeCheckin(): boolean {
    const c = this.consulta();
    return !!c && c.status === 'Marcado' && c.inicio.slice(0, 10) === hojeTexto();
  }

  protected async checkin(): Promise<void> {
    await this.executar(`/agenda/${this.consulta()!.id}/checkin`, {}, `${this.consulta()!.paciente} está aguardando.`);
  }

  protected async abrirRemarcar(): Promise<void> {
    this.modo.set('remarcar');
    await this.carregarLivres();
  }

  protected async trocarData(valor: string): Promise<void> {
    if (!valor) return;
    this.novaData.set(valor);
    await this.carregarLivres();
  }

  protected async remarcar(h: Horario): Promise<void> {
    await this.executar(`/agenda/${this.consulta()!.id}/remarcar`, { inicio: h.inicio }, `Consulta remarcada para ${h.hora}.`);
  }

  protected async cancelar(): Promise<void> {
    await this.executar(`/agenda/${this.consulta()!.id}/cancelar`, {}, 'Consulta cancelada.');
  }

  private async carregarLivres(): Promise<void> {
    const c = this.consulta();
    if (!c) return;
    try {
      const horarios = await this.api.get<Horario[]>('/agenda', { data: this.novaData(), profissionalId: c.profissionalId });
      this.livres.set(horarios.filter((h) => !h.passou && !h.agendamento));
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    }
  }

  private async executar(rota: string, corpo: unknown, mensagem: string): Promise<void> {
    this.salvando.set(true);
    this.erro.set('');
    try {
      await this.api.post(rota, corpo);
      this.avisos.ok(mensagem);
      this.alterada.emit();
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
