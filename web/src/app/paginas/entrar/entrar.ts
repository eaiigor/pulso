import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { ServidorService } from '../../core/servidor.service';
import { Logo } from '../../layout/logo';

// Usuários de demonstração (dados fictícios), criados pela API na subida.
const SENHA_DEMO = 'Pulso@demo1';
const USUARIOS_DEMO = [
  { perfil: 'Recepção', email: 'recepcao@pulso.demo' },
  { perfil: 'Profissional', email: 'medico@pulso.demo' },
  { perfil: 'Administração', email: 'admin@pulso.demo' },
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
