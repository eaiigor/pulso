import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { Api, mensagemDeErro } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Avisos } from '../../core/avisos';
import { Agendamento, Profissional } from '../../core/modelos';
import { TempoReal } from '../../core/tempo-real';
import { Atender } from './atender';

/** Fila do dia: quem ainda vai chegar, quem está aguardando e quem está em atendimento. */
@Component({
  selector: 'app-atendimento',
  imports: [Atender],
  templateUrl: './atendimento.html',
  styleUrl: './atendimento.scss',
})
export class Atendimento {
  private readonly api = inject(Api);
  private readonly avisos = inject(Avisos);
  protected readonly auth = inject(AuthService);
  protected readonly tempoReal = inject(TempoReal);

  protected readonly profissionais = signal<Profissional[]>([]);
  /** '' = todos os profissionais. */
  protected readonly profissionalId = signal('');
  protected readonly consultas = signal<Agendamento[] | null>(null);
  protected readonly ocupado = signal<string | null>(null); // id da consulta com ação em andamento
  protected readonly erro = signal('');

  // Atualiza o "aguardando há X min" a cada 30 segundos.
  protected readonly agora = signal(Date.now());

  protected readonly emAtendimento = computed(() => this.porStatus('EmAtendimento'));
  protected readonly aguardando = computed(() => this.porStatus('Chegou'));
  protected readonly aChegar = computed(() => this.porStatus('Marcado'));
  protected readonly atendidos = computed(() => this.porStatus('Atendido').length);

  /** Consulta aberta na janela de atendimento. */
  protected readonly atendendo = signal<Agendamento | null>(null);

  constructor() {
    const destruir = inject(DestroyRef);
    const relogio = setInterval(() => this.agora.set(Date.now()), 30_000);
    const pararDeOuvir = this.tempoReal.aoMudarFila(() => this.carregar());
    destruir.onDestroy(() => {
      clearInterval(relogio);
      pararDeOuvir();
    });

    this.iniciar();
  }

  protected escolher(id: string): void {
    this.profissionalId.set(id);
    this.consultas.set(null);
    this.carregar();
  }

  protected minutosEsperando(c: Agendamento): number {
    return c.chegouEm ? Math.max(0, Math.floor((this.agora() - Date.parse(c.chegouEm)) / 60_000)) : 0;
  }

  /** Recepção e admin chamam qualquer paciente; o profissional, só os dele. */
  protected podeChamar(c: Agendamento): boolean {
    return this.auth.podeAgendar() || c.profissionalId === this.auth.usuario()?.profissionalId;
  }

  /** Finalizar é do profissional da consulta (ou do admin); a recepção não finaliza. */
  protected podeFinalizar(c: Agendamento): boolean {
    const u = this.auth.usuario();
    return !!u && (u.perfis.includes('admin') || c.profissionalId === u.profissionalId);
  }

  protected aoFinalizar(): void {
    this.atendendo.set(null);
    this.carregar();
  }

  protected async checkin(c: Agendamento): Promise<void> {
    await this.agir(c, 'checkin', `${c.paciente} está aguardando.`);
  }

  protected async chamar(c: Agendamento): Promise<void> {
    await this.agir(c, 'chamar', `${c.paciente} foi chamado no painel.`);
  }

  private porStatus(status: Agendamento['status']): Agendamento[] {
    return (this.consultas() ?? []).filter((c) => c.status === status);
  }

  private async agir(c: Agendamento, acao: 'checkin' | 'chamar', mensagem: string): Promise<void> {
    this.ocupado.set(c.id);
    try {
      await this.api.post(`/agenda/${c.id}/${acao}`);
      this.avisos.ok(mensagem);
      await this.carregar();
    } catch (e) {
      this.avisos.erro(mensagemDeErro(e));
    } finally {
      this.ocupado.set(null);
    }
  }

  private async iniciar(): Promise<void> {
    this.profissionais.set(await this.api.get<Profissional[]>('/profissionais').catch(() => []));
    // O profissional já abre na própria fila (se a página abriu direto, espera saber quem está logado).
    if (!this.auth.usuario()) await this.auth.carregarUsuario().catch(() => undefined);
    const meu = this.auth.usuario()?.profissionalId;
    if (meu) this.profissionalId.set(meu);
    await this.carregar();
  }

  private async carregar(): Promise<void> {
    try {
      const filtro: Record<string, string> = this.profissionalId() ? { profissionalId: this.profissionalId() } : {};
      this.consultas.set(await this.api.get<Agendamento[]>('/fila', filtro));
      this.erro.set('');
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    }
  }
}
