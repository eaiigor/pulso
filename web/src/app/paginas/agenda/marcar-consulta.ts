import { Component, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, mensagemDeErro } from '../../core/api';
import { Avisos } from '../../core/avisos';
import { Horario, PacienteResumo } from '../../core/modelos';
import { Janela } from '../../layout/janela';

/** Janela para marcar uma consulta num horário livre: escolhe o paciente e confirma. */
@Component({
  selector: 'app-marcar-consulta',
  imports: [FormsModule, Janela],
  templateUrl: './marcar-consulta.html',
})
export class MarcarConsulta {
  private readonly api = inject(Api);
  private readonly avisos = inject(Avisos);

  readonly horario = input<Horario | null>(null);
  readonly profissionalId = input('');
  readonly fechar = output<void>();
  readonly marcada = output<void>();

  protected busca = '';
  protected observacao = '';
  protected readonly resultados = signal<PacienteResumo[]>([]);
  protected readonly escolhido = signal<PacienteResumo | null>(null);
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');
  private espera?: ReturnType<typeof setTimeout>;

  constructor() {
    // Ao abrir, começa do zero.
    effect(() => {
      if (!this.horario()) return;
      untracked(() => {
        this.busca = '';
        this.observacao = '';
        this.escolhido.set(null);
        this.erro.set('');
        this.buscar();
      });
    });
  }

  protected aoDigitar(): void {
    clearTimeout(this.espera);
    this.espera = setTimeout(() => this.buscar(), 250);
  }

  protected async confirmar(): Promise<void> {
    const paciente = this.escolhido();
    const horario = this.horario();
    if (!paciente || !horario) return;

    this.salvando.set(true);
    this.erro.set('');
    try {
      await this.api.post('/agenda', {
        pacienteId: paciente.id,
        profissionalId: this.profissionalId(),
        inicio: horario.inicio,
        observacao: this.observacao,
      });
      this.avisos.ok(`Consulta marcada às ${horario.hora}.`);
      this.marcada.emit();
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  private async buscar(): Promise<void> {
    try {
      const lista = await this.api.get<PacienteResumo[]>('/pacientes', { busca: this.busca });
      this.resultados.set(lista.slice(0, 6));
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    }
  }
}
