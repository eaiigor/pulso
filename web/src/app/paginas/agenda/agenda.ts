import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { Api, mensagemDeErro } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { hojeTexto, paraDate, somarDias } from '../../core/datas';
import { Agendamento, Horario, NOMES_STATUS, Profissional } from '../../core/modelos';
import { ConsultaDetalhe } from './consulta-detalhe';
import { MarcarConsulta } from './marcar-consulta';

const CHAVE_MODO = 'pulso.agenda.modo';
const TODOS = '';

/** A agenda de um profissional no dia. Com "Todos", a tela mostra uma coluna para cada. */
interface Coluna {
  profissional: Profissional;
  horarios: Horario[];
}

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
  protected readonly todos = TODOS;

  protected readonly data = signal(hojeTexto());
  protected readonly profissionais = signal<Profissional[]>([]);
  /** Filtro: o id de um profissional, ou "" para ver todos juntos. */
  protected readonly profissionalId = signal(TODOS);
  protected readonly colunas = signal<Coluna[]>([]);
  protected readonly carregando = signal(true);
  protected readonly erro = signal('');

  // Como ver: "agenda" (linha do tempo do dia) ou "cards". A escolha fica salva no navegador.
  protected readonly modo = signal<'agenda' | 'cards'>(localStorage.getItem(CHAVE_MODO) === 'cards' ? 'cards' : 'agenda');

  /** Os horários do dia (iguais para todos os profissionais): as linhas da agenda. */
  protected readonly linhas = computed(() => this.colunas()[0]?.horarios ?? []);

  // Relógio da tela, para a linha de "agora" andar sozinha.
  private readonly agora = signal(Date.now());

  /** Altura (em %) da linha de "agora" na linha do tempo; null em outro dia ou fora do expediente. */
  protected readonly posicaoAgora = computed(() => {
    const lista = this.linhas();
    if (this.data() !== hojeTexto() || lista.length === 0) return null;
    const inicio = Date.parse(lista[0].inicio);
    const fim = inicio + lista.length * this.duracaoMs();
    const agora = this.agora();
    return agora < inicio || agora > fim ? null : ((agora - inicio) / (fim - inicio)) * 100;
  });

  protected readonly horaAgora = computed(() => hora(this.agora()));

  // Janelas abertas: horário livre escolhido para marcar (e de qual profissional), ou consulta escolhida para ver.
  protected readonly marcarEm = signal<Horario | null>(null);
  protected readonly marcarCom = signal('');
  protected readonly consultaAberta = signal<Agendamento | null>(null);

  constructor() {
    this.iniciar();
    const relogio = setInterval(() => this.agora.set(Date.now()), 60_000);
    inject(DestroyRef).onDestroy(() => clearInterval(relogio));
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

  protected trocarModo(modo: 'agenda' | 'cards'): void {
    this.modo.set(modo);
    localStorage.setItem(CHAVE_MODO, modo);
  }

  protected clicarHorario(h: Horario, profissionalId: string): void {
    if (h.agendamento) {
      this.consultaAberta.set(h.agendamento);
    } else if (!h.passou && this.auth.podeAgendar()) {
      this.marcarCom.set(profissionalId);
      this.marcarEm.set(h);
    }
  }

  protected aoMudarAgenda(): void {
    this.marcarEm.set(null);
    this.consultaAberta.set(null);
    this.carregar();
  }

  /** Horário que já passou e ficou vazio não interessa mais na visão de cards: some da tela. */
  protected visiveis(horarios: Horario[]): Horario[] {
    return horarios.filter((h) => !h.passou || h.agendamento);
  }

  /** Hora em que a consulta termina (início + duração de um horário). */
  protected fimDe(h: Horario): string {
    return hora(Date.parse(h.inicio) + this.duracaoMs());
  }

  /** Duração de um horário: a distância entre os dois primeiros (30 min se não der para saber). */
  private duracaoMs(): number {
    const [a, b] = this.linhas();
    return a && b ? Date.parse(b.inicio) - Date.parse(a.inicio) : 30 * 60_000;
  }

  private async iniciar(): Promise<void> {
    try {
      this.profissionais.set(await this.api.get<Profissional[]>('/profissionais'));
      await this.carregar();
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
      this.carregando.set(false);
    }
  }

  private async carregar(): Promise<void> {
    const escolhidos = this.profissionais().filter((p) => this.profissionalId() === TODOS || p.id === this.profissionalId());
    if (escolhidos.length === 0) return;
    this.carregando.set(true);
    try {
      const data = this.data();
      const colunas = await Promise.all(
        escolhidos.map(async (profissional) => ({
          profissional,
          horarios: await this.api.get<Horario[]>('/agenda', { data, profissionalId: profissional.id }),
        })),
      );
      // Se a pessoa trocou de dia ou de filtro enquanto carregava, esta resposta já não vale.
      if (data !== this.data()) return;
      this.colunas.set(colunas);
      this.erro.set('');
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.carregando.set(false);
    }
  }
}

const hora = (ms: number) => new Date(ms).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
