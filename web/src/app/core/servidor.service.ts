import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';

export type EstadoServidor = 'verificando' | 'acordando' | 'pronto' | 'fora';

/**
 * A API gratuita "dorme" quando ninguém usa. Este serviço chama /saude logo na abertura
 * para acordá-la e avisa a tela se estiver demorando.
 */
@Injectable({ providedIn: 'root' })
export class ServidorService {
  private readonly http = inject(HttpClient);

  readonly estado = signal<EstadoServidor>('verificando');

  async acordar(): Promise<void> {
    // Se responder rápido, nem mostra o aviso.
    const aviso = setTimeout(() => this.estado.set('acordando'), 1500);

    for (let tentativa = 0; tentativa < 12; tentativa++) {
      try {
        await firstValueFrom(this.http.get(`${environment.apiUrl}/saude`));
        clearTimeout(aviso);
        this.estado.set('pronto');
        return;
      } catch {
        await esperar(5000);
      }
    }

    clearTimeout(aviso);
    this.estado.set('fora');
  }
}

const esperar = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));
