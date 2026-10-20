import { Routes } from '@angular/router';
import { authGuard, visitanteGuard } from './core/auth.guard';

export const routes: Routes = [
  {
    path: 'entrar',
    canActivate: [visitanteGuard],
    title: 'Entrar · Pulso',
    loadComponent: () => import('./paginas/entrar/entrar').then((m) => m.Entrar),
  },
  {
    // Painel da TV da recepção: aberto, sem login e sem o menu.
    path: 'painel',
    title: 'Painel de chamada · Pulso',
    loadComponent: () => import('./paginas/painel/painel').then((m) => m.Painel),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      {
        path: '',
        title: 'Início · Pulso',
        loadComponent: () => import('./paginas/inicio/inicio').then((m) => m.Inicio),
      },
      {
        path: 'agenda',
        title: 'Agenda · Pulso',
        loadComponent: () => import('./paginas/agenda/agenda').then((m) => m.Agenda),
      },
      {
        path: 'pacientes',
        title: 'Pacientes · Pulso',
        loadComponent: () => import('./paginas/pacientes/pacientes').then((m) => m.Pacientes),
      },
      {
        path: 'atendimento',
        title: 'Atendimento · Pulso',
        loadComponent: () => import('./paginas/atendimento/atendimento').then((m) => m.Atendimento),
      },
      {
        path: 'faturamento',
        title: 'Faturamento · Pulso',
        loadComponent: () => import('./paginas/faturamento/faturamento').then((m) => m.Faturamento),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
