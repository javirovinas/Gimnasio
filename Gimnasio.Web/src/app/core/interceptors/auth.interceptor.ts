import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';

const esRutaDeAuth = (url: string) => url.includes('/auth/login') || url.includes('/auth/registro') || url.includes('/auth/refresh');

/**
 * Adjunta el access token a toda petición a la API y, si la respuesta es 401, intenta
 * refrescar la sesión una vez y repite la petición original. Si el refresco también
 * falla, cierra sesión y manda a /login (el token o el refresh token ya no sirven).
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  const token = authService.getAccessToken();
  const peticionConToken = token && !esRutaDeAuth(req.url)
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;

  return next(peticionConToken).pipe(
    catchError((error: unknown) => {
      const esNoAutorizado = error instanceof HttpErrorResponse && error.status === 401;
      if (!esNoAutorizado || esRutaDeAuth(req.url)) {
        return throwError(() => error);
      }

      return authService.refrescar().pipe(
        switchMap(() => {
          const nuevoToken = authService.getAccessToken();
          const reintento = req.clone({ setHeaders: { Authorization: `Bearer ${nuevoToken}` } });
          return next(reintento);
        }),
        catchError((errorRefresco: unknown) => {
          authService.limpiarSesion();
          router.navigate(['/login']);
          return throwError(() => errorRefresco);
        }),
      );
    }),
  );
};
