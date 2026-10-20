import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, mensagemDeErro } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { idade } from '../../core/datas';
import { PacienteResumo } from '../../core/modelos';
import { PacienteForm } from './paciente-form';

@Component({
  selector: 'app-pacientes',
  imports: [FormsModule, PacienteForm],
  templateUrl: './pacientes.html',
  styleUrl: './pacientes.scss',
})
export class Pacientes {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);
  protected readonly idade = idade;

  protected readonly pacientes = signal<PacienteResumo[]>([]);
  protected readonly carregando = signal(true);
  protected readonly erro = signal('');
  protected busca = '';

  /** null = janela fechada; '' = novo paciente; id = editando. */
  protected readonly editando = signal<string | null>(null);

  private espera?: ReturnType<typeof setTimeout>;

  constructor() {
    this.carregar();
  }

  // Espera a pessoa parar de digitar antes de buscar.
  protected aoDigitar(): void {
    clearTimeout(this.espera);
    this.espera = setTimeout(() => this.carregar(), 300);
  }

  protected async carregar(): Promise<void> {
    this.carregando.set(true);
    try {
      this.pacientes.set(await this.api.get<PacienteResumo[]>('/pacientes', { busca: this.busca }));
      this.erro.set('');
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  protected aoSalvar(): void {
    this.editando.set(null);
    this.carregar();
  }
}
