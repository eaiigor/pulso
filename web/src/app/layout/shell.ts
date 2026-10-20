import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { nomePerfil } from '../core/perfis';
import { TemaService } from '../core/tema.service';
import { Logo } from './logo';

interface ItemMenu {
  rota: string;
  nome: string;
  icone: string; // traço do ícone (path de um SVG 24x24)
  soQuemAgenda?: boolean;
}

const ITENS: ItemMenu[] = [
  { rota: '/', nome: 'Início', icone: 'M3 10.5 12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1Z' },
  { rota: '/agenda', nome: 'Agenda', icone: 'M5 5h14a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1ZM4 10h16M8 3v4M16 3v4' },
  { rota: '/atendimento', nome: 'Atendimento', icone: 'M3 12h4l2-5 4 10 2-5h6' },
  { rota: '/pacientes', nome: 'Pacientes', icone: 'M15 20v-1a4 4 0 0 0-4-4H7a4 4 0 0 0-4 4v1M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM21 20v-1a4 4 0 0 0-3-3.9M15 3.1a4 4 0 0 1 0 7.8' },
  { rota: '/faturamento', nome: 'Faturamento', icone: 'M14 3H6a1 1 0 0 0-1 1v16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V8ZM14 3v5h5M9 13h6M9 17h4', soQuemAgenda: true },
];

/** Estrutura das telas internas: menu lateral (vira gaveta no celular), usuário e tema. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Logo],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
  host: { '(document:keydown.escape)': 'menuAberto.set(false)' },
})
export class Shell {
  protected readonly auth = inject(AuthService);
  protected readonly tema = inject(TemaService);
  protected readonly nomePerfil = nomePerfil;

  /** Só faz diferença no celular, onde o menu abre por cima da tela. */
  protected readonly menuAberto = signal(false);
  protected readonly itens = computed(() => ITENS.filter((i) => !i.soQuemAgenda || this.auth.podeAgendar()));

  constructor() {
    if (!this.auth.usuario()) this.auth.carregarUsuario().catch(() => this.auth.sair());
  }
}
