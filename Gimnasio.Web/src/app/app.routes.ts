import { Routes } from '@angular/router';
import { Login } from './features/auth/login';
import { Registro } from './features/auth/registro';
import { Calendario } from './features/calendario';
import { MisReservas } from './features/mis-reservas';
import { Perfil } from './features/perfil';
import { AdminClases } from './features/admin/clases';
import { Clientes } from './features/admin/clientes';
import { ClienteDetalle } from './features/admin/cliente-detalle';
import { authGuard, gestorGuard } from './core/guards/auth.guard';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'calendario' },
  { path: 'login', component: Login },
  { path: 'registro', component: Registro },
  { path: 'calendario', component: Calendario, canActivate: [authGuard] },
  { path: 'mis-reservas', component: MisReservas, canActivate: [authGuard] },
  { path: 'perfil', component: Perfil, canActivate: [authGuard] },
  { path: 'gestion/clases', component: AdminClases, canActivate: [authGuard, gestorGuard] },
  { path: 'gestion/clientes', component: Clientes, canActivate: [authGuard, gestorGuard] },
  { path: 'gestion/clientes/:id', component: ClienteDetalle, canActivate: [authGuard, gestorGuard] },
  { path: '**', redirectTo: 'calendario' },
];
