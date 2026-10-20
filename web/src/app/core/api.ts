import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';

/** Chamadas à API em forma de Promise (async/await), que deixam o código das telas mais direto. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  get<T>(rota: string, parametros: Record<string, string> = {}): Promise<T> {
    return firstValueFrom(
      this.http.get<T>(environment.apiUrl + rota, { params: new HttpParams({ fromObject: parametros }) }),
    );
  }

  post<T>(rota: string, corpo: unknown = {}): Promise<T> {
    return firstValueFrom(this.http.post<T>(environment.apiUrl + rota, corpo));
  }

  put<T>(rota: string, corpo: unknown): Promise<T> {
    return firstValueFrom(this.http.put<T>(environment.apiUrl + rota, corpo));
  }

  /** Baixa um arquivo da API (com o login) e salva no computador com o nome informado. */
  async baixar(rota: string, nomeArquivo: string): Promise<void> {
    const arquivo = await firstValueFrom(this.http.get(environment.apiUrl + rota, { responseType: 'blob' }));
    const link = document.createElement('a');
    link.href = URL.createObjectURL(arquivo);
    link.download = nomeArquivo;
    link.click();
    URL.revokeObjectURL(link.href);
  }

  /** Lê um arquivo de texto da API, respeitando a codificação dele (o XML TISS é ISO-8859-1). */
  async texto(rota: string): Promise<string> {
    const arquivo = await firstValueFrom(this.http.get(environment.apiUrl + rota, { responseType: 'arraybuffer' }));
    return new TextDecoder('iso-8859-1').decode(arquivo);
  }
}

/** Tira a mensagem amigável de um erro da API (ProblemDetails). */
export function mensagemDeErro(erro: unknown): string {
  if (erro instanceof HttpErrorResponse) {
    const corpo = erro.error as { detail?: string; errors?: Record<string, string[]> } | null;
    if (corpo?.errors) return Object.values(corpo.errors).flat()[0];
    if (corpo?.detail) return corpo.detail;
    if (erro.status === 0) return 'Sem conexão com o servidor.';
    if (erro.status === 403) return 'Seu perfil não pode fazer isso.';
  }
  return 'Algo deu errado. Tente de novo.';
}
