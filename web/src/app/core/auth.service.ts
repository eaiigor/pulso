import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';

export interface Usuario {
  email: string;
  nome: string;
  perfis: string[];
  /** Preenchido quando o usuário é um profissional que atende. */
  profissionalId: string | null;
}

const CHAVE_TOKEN = 'pulso.token';

/** Login, logout e o usuário logado. O token fica no sessionStorage (some ao fechar a aba). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  readonly token = signal<string | null>(lerToken());
  readonly usuario = signal<Usuario | null>(null);
  readonly logado = computed(() => this.token() !== null);

  /** Recepção e administração cadastram pacientes e mexem na agenda; o profissional só consulta. */
  readonly podeAgendar = computed(() =>
    (this.usuario()?.perfis ?? []).some((p) => p === 'admin' || p === 'recepcao'),
  );

  async entrar(email: string, senha: string): Promise<void> {
    const resposta = await firstValueFrom(
      this.http.post<{ accessToken: string }>(`${environment.apiUrl}/auth/login`, {
        email,
        password: senha,
      }),
    );
    this.salvarToken(resposta.accessToken);
    await this.carregarUsuario();
  }

  async carregarUsuario(): Promise<void> {
    const usuario = await firstValueFrom(this.http.get<Usuario>(`${environment.apiUrl}/auth/me`));
    this.usuario.set(usuario);
  }

  sair(): void {
    this.salvarToken(null);
    this.usuario.set(null);
    this.router.navigateByUrl('/entrar');
  }

  private salvarToken(token: string | null): void {
    this.token.set(token);
    try {
      if (token) sessionStorage.setItem(CHAVE_TOKEN, token);
      else sessionStorage.removeItem(CHAVE_TOKEN);
    } catch {
      // Sem sessionStorage (aba anônima restrita): o login vale só enquanto a página estiver aberta.
    }
  }
}

function lerToken(): string | null {
  try {
    return sessionStorage.getItem(CHAVE_TOKEN);
  } catch {
    return null;
  }
}
