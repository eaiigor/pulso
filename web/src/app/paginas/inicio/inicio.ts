import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { AuthService } from '../../core/auth.service';
import { Agendamento } from '../../core/modelos';
import { nomePerfil } from '../../core/perfis';
import { TempoReal } from '../../core/tempo-real';

@Component({
  selector: 'app-inicio',
  imports: [DatePipe, RouterLink],
  templateUrl: './inicio.html',
  styleUrl: './inicio.scss',
})
export class Inicio {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);
  protected readonly hoje = new Date();
  protected readonly nomePerfil = nomePerfil;

  /** Consultas de hoje. null enquanto carrega. */
  protected readonly consultas = signal<Agendamento[] | null>(null);
  protected readonly aguardando = computed(() => (this.consultas() ?? []).filter((c) => c.status === 'Chegou'));
  protected readonly emAtendimento = computed(
    () => (this.consultas() ?? []).filter((c) => c.status === 'EmAtendimento').length,
  );

  protected readonly saudacao = computed(() => {
    const hora = this.hoje.getHours();
    const periodo = hora < 12 ? 'Bom dia' : hora < 18 ? 'Boa tarde' : 'Boa noite';
    const nome = this.auth.usuario()?.nome;
    return nome ? `${periodo}, ${nomeCurto(nome)}` : periodo;
  });

  constructor() {
    // A fila muda o tempo todo: atualiza sozinha quando alguém faz check-in ou é chamado.
    inject(DestroyRef).onDestroy(inject(TempoReal).aoMudarFila(() => this.carregar()));
    this.carregar();
  }

  private carregar(): void {
    this.api
      .get<Agendamento[]>('/agenda/consultas')
      .then((lista) => this.consultas.set(lista))
      .catch(() => this.consultas.set([]));
  }
}

/** Primeiro nome, mantendo o título junto: "Dr. Paulo Prado" vira "Dr. Paulo". */
function nomeCurto(nome: string): string {
  const [primeira, segunda] = nome.split(' ');
  return primeira.endsWith('.') && segunda ? `${primeira} ${segunda}` : primeira;
}
