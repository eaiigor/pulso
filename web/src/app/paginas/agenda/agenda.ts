import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Api, mensagemDeErro } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { hojeTexto, paraDate, somarDias } from '../../core/datas';
import { Agendamento, Horario, NOMES_STATUS, Profissional } from '../../core/modelos';
import { ConsultaDetalhe } from './consulta-detalhe';
import { MarcarConsulta } from './marcar-consulta';

@Component({
  selector: 'app-agenda',
  imports: [DatePipe, MarcarConsulta, ConsultaDetalhe],
  templateUrl: './agenda.html',
  styleUrl: './agenda.scss',
})
export class Agenda {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);
  protected readonly paraDate = paraDate;
  protected readonly nomesStatus = NOMES_STATUS;

  protected readonly data = signal(hojeTexto());
  protected readonly profissionais = signal<Profissional[]>([]);
  protected readonly profissionalId = signal('');
  protected readonly horarios = signal<Horario[]>([]);

  // Horário que já passou e ficou vazio não interessa mais: some da tela.
  protected readonly visiveis = computed(() => this.horarios().filter((h) => !h.passou || h.agendamento));
  protected readonly carregando = signal(true);
  protected readonly erro = signal('');

  // Janelas abertas: horário livre escolhido para marcar, ou consulta escolhida para ver.
  protected readonly marcarEm = signal<Horario | null>(null);
  protected readonly consultaAberta = signal<Agendamento | null>(null);

  constructor() {
    this.iniciar();
  }

  protected irPara(dias: number | 'hoje'): void {
    this.data.set(dias === 'hoje' ? hojeTexto() : somarDias(this.data(), dias));
    this.carregar();
  }

  protected escolherData(valor: string): void {
    if (!valor) return;
    this.data.set(valor);
    this.carregar();
  }

  protected escolherProfissional(id: string): void {
    this.profissionalId.set(id);
    this.carregar();
  }

  protected clicarHorario(h: Horario): void {
    if (h.agendamento) this.consultaAberta.set(h.agendamento);
    else if (!h.passou && this.auth.podeAgendar()) this.marcarEm.set(h);
  }

  protected aoMudarAgenda(): void {
    this.marcarEm.set(null);
    this.consultaAberta.set(null);
    this.carregar();
  }

  private async iniciar(): Promise<void> {
    try {
      const lista = await this.api.get<Profissional[]>('/profissionais');
      this.profissionais.set(lista);
      this.profissionalId.set(lista[0]?.id ?? '');
      await this.carregar();
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
      this.carregando.set(false);
    }
  }

  private async carregar(): Promise<void> {
    if (!this.profissionalId()) return;
    this.carregando.set(true);
    try {
      this.horarios.set(
        await this.api.get<Horario[]>('/agenda', { data: this.data(), profissionalId: this.profissionalId() }),
      );
      this.erro.set('');
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.carregando.set(false);
    }
  }
}
