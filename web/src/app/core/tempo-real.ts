import { Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { environment } from '../../environments/environment';
import { Chamada } from './modelos';

/**
 * Conexão em tempo real com a API (SignalR). Uma só para o site todo.
 * Avisa quando alguém é chamado no painel e quando a fila do dia muda.
 */
@Injectable({ providedIn: 'root' })
export class TempoReal {
  readonly conectado = signal(false);
  private conexao?: HubConnection;

  /** Chama a função a cada chamada no painel. Devolve a função para parar de ouvir. */
  aoChamar(funcao: (chamada: Chamada) => void): () => void {
    return this.ouvir('chamada', funcao);
  }

  /** Chama a função quando a fila do dia muda (check-in, chamada, consulta marcada ou cancelada). */
  aoMudarFila(funcao: () => void): () => void {
    return this.ouvir('filaMudou', funcao);
  }

  private ouvir<T>(evento: string, funcao: (dado: T) => void): () => void {
    const conexao = this.conectar();
    conexao.on(evento, funcao);
    return () => conexao.off(evento, funcao);
  }

  private conectar(): HubConnection {
    if (this.conexao) return this.conexao;

    this.conexao = new HubConnectionBuilder()
      .withUrl(`${environment.apiUrl}/hubs/painel`, { withCredentials: false })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    this.conexao.onreconnecting(() => this.conectado.set(false));
    this.conexao.onreconnected(() => this.conectado.set(true));
    this.conexao.onclose(() => this.conectado.set(false));
    this.iniciar();
    return this.conexao;
  }

  // A API gratuita pode estar dormindo: tenta de novo até conseguir.
  private async iniciar(): Promise<void> {
    while (this.conexao && this.conexao.state === HubConnectionState.Disconnected) {
      try {
        await this.conexao.start();
        this.conectado.set(true);
      } catch {
        await new Promise((r) => setTimeout(r, 5000));
      }
    }
  }
}
