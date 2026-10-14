import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.getAccessToken()) return true;

  router.navigate(['/login']);
  return false;
};

export const adminGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.rol() === 'Admin') return true;

  router.navigate(['/calendario']);
  return false;
};

/** Admin o Profesor: ambos gestionan clases, clientes, membresías, bonos y reservas. */
export const gestorGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.rol() === 'Admin' || authService.rol() === 'Profesor') return true;

  router.navigate(['/calendario']);
  return false;
};
