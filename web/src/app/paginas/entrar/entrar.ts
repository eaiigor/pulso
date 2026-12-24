import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { ServidorService } from '../../core/servidor.service';
import { Logo } from '../../layout/logo';

// Usuários de demonstração (dados fictícios), criados pela API na subida.
const SENHA_DEMO = 'Pulso@demo1';
// O que cada perfil faz, para quem testa a demo saber por onde começar.
const USUARIOS_DEMO = [
  {
    perfil: 'Recepção',
    email: 'recepcao@pulso.demo',
    faz: 'Cadastra pacientes, marca e remarca consultas, faz o check-in e acompanha as guias.',
  },
  {
    perfil: 'Profissional',
    email: 'medico@pulso.demo',
    faz: 'Dr. Paulo: vê a agenda, chama os próprios pacientes no painel e finaliza o atendimento.',
  },
  {
    perfil: 'Administração',
    email: 'admin@pulso.demo',
    faz: 'Pode tudo da recepção e também finalizar qualquer atendimento.',
  },
];

@Component({
  selector: 'app-entrar',
  imports: [FormsModule, Logo],
  templateUrl: './entrar.html',
  styleUrl: './entrar.scss',
})
export class Entrar {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly servidor = inject(ServidorService);

  protected readonly demos = USUARIOS_DEMO;
  /** Perfil sob o mouse: a linha de explicação mostra ele; sem mouse, mostra o escolhido. */
  protected readonly perfilEmFoco = signal('');

  protected explicacao(): string {
    const email = this.perfilEmFoco() || this.email;
    return this.demos.find((d) => d.email === email)?.faz ?? 'Escolha um perfil para ver o que ele faz.';
  }
  protected email = '';
  protected senha = '';
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected usarDemo(email: string): void {
    this.email = email;
    this.senha = SENHA_DEMO;
    this.erro.set('');
  }

  protected async entrar(): Promise<void> {
    if (!this.email || !this.senha) {
      this.erro.set('Informe e-mail e senha.');
      return;
    }

    this.enviando.set(true);
    this.erro.set('');
    try {
      await this.auth.entrar(this.email, this.senha);
      await this.router.navigateByUrl('/');
    } catch (e) {
      const status = (e as HttpErrorResponse).status;
      this.erro.set(
        status === 401
          ? 'E-mail ou senha incorretos.'
          : 'Não foi possível falar com o servidor. Tente de novo em alguns segundos.',
      );
    } finally {
      this.enviando.set(false);
    }
  }
}
