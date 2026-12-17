import { Routes } from '@angular/router';
import { painelGuard } from './core/auth';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./agendar/agendar.component').then((m) => m.AgendarComponent), title: 'Agendar · navalha&flor' },
  { path: 'painel/login', loadComponent: () => import('./painel/login.component').then((m) => m.LoginComponent), title: 'Entrar no painel · navalha&flor' },
  { path: 'painel', canActivate: [painelGuard], loadComponent: () => import('./painel/painel.component').then((m) => m.PainelComponent), title: 'Painel · navalha&flor' },
  { path: '**', redirectTo: '' },
];
