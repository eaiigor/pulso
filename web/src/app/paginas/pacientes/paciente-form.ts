import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, mensagemDeErro } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Avisos } from '../../core/avisos';
import { mascaraCpf, mascaraTelefone } from '../../core/mascaras';
import { Convenio, PacienteDetalhe, PacienteEntrada } from '../../core/modelos';
import { Janela } from '../../layout/janela';

const vazio = (): PacienteEntrada => ({
  nome: '',
  cpf: '',
  dataNascimento: '',
  telefone: '',
  email: '',
  convenioId: '',
  carteirinha: '',
  plano: '',
});

/** Cadastro e edição de paciente, numa janela. */
@Component({
  selector: 'app-paciente-form',
  imports: [FormsModule, Janela],
  templateUrl: './paciente-form.html',
})
export class PacienteForm {
  private readonly api = inject(Api);
  private readonly avisos = inject(Avisos);
  protected readonly auth = inject(AuthService);
  protected readonly mascaraCpf = mascaraCpf;
  protected readonly mascaraTelefone = mascaraTelefone;

  /** null = fechada; '' = novo paciente; id = editar. */
  readonly pacienteId = input<string | null>(null);
  readonly fechar = output<void>();
  readonly salvo = output<void>();

  protected readonly convenios = signal<Convenio[]>([]);
  protected readonly dados = signal<PacienteEntrada>(vazio());
  protected readonly carregando = signal(false);
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');

  protected readonly novo = computed(() => this.pacienteId() === '');
  protected readonly particular = computed(
    () => this.convenios().find((c) => c.id === this.dados().convenioId)?.registroAns === null,
  );

  constructor() {
    this.api.get<Convenio[]>('/convenios').then((c) => {
      this.convenios.set(c);
      if (!this.dados().convenioId) this.alterar('convenioId', c[0]?.id ?? '');
    });

    // Toda vez que a janela abre: formulário em branco (novo) ou dados do paciente (editar).
    effect(() => {
      const id = this.pacienteId();
      untracked(() => {
        this.erro.set('');
        if (id === '') this.dados.set({ ...vazio(), convenioId: this.convenios()[0]?.id ?? '' });
        else if (id) this.abrir(id);
      });
    });
  }

  protected alterar<K extends keyof PacienteEntrada>(campo: K, valor: PacienteEntrada[K]): void {
    this.dados.update((d) => ({ ...d, [campo]: valor }));
  }

  protected async salvar(): Promise<void> {
    this.salvando.set(true);
    this.erro.set('');
    try {
      const id = this.pacienteId();
      if (this.novo()) await this.api.post('/pacientes', this.dados());
      else await this.api.put(`/pacientes/${id}`, this.dados());
      this.avisos.ok(this.novo() ? 'Paciente cadastrado.' : 'Dados atualizados.');
      this.salvo.emit();
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  private async abrir(id: string): Promise<void> {
    this.carregando.set(true);
    try {
      const p = await this.api.get<PacienteDetalhe>(`/pacientes/${id}`);
      this.dados.set({
        nome: p.nome,
        cpf: p.cpf,
        dataNascimento: p.dataNascimento,
        telefone: mascaraTelefone(p.telefone),
        email: p.email ?? '',
        convenioId: p.convenioId,
        carteirinha: p.carteirinha ?? '',
        plano: p.plano ?? '',
      });
    } catch (e) {
      this.erro.set(mensagemDeErro(e));
    } finally {
      this.carregando.set(false);
    }
  }
}
