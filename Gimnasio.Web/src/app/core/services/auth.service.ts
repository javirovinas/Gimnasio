import { HttpClient } from '@angular/common/http';
import { Injectable, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthRespuestaDto, LoginDto, RegistroDto } from '../models/auth.models';
import { Rol } from '../models/usuario.models';

const CLAVE_TOKEN = 'gimnasio_token';
const CLAVE_REFRESH_TOKEN = 'gimnasio_refresh_token';
const CLAIM_ROL = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';

interface PayloadToken {
  sub: string;
  nombre: string;
  [CLAIM_ROL]: Rol;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  /** Señal reactiva para que el nav y los guards sepan si hay sesión sin decodificar el token cada vez. */
  readonly autenticado = signal(this.getAccessToken() !== null);
  readonly rol = signal<Rol | null>(this.leerRolDeToken());

  constructor(private readonly http: HttpClient) {}

  login(dto: LoginDto): Observable<AuthRespuestaDto> {
    return this.http
      .post<AuthRespuestaDto>(`${environment.apiUrl}/auth/login`, dto)
      .pipe(tap((respuesta) => this.guardarSesion(respuesta)));
  }

  registrar(dto: RegistroDto): Observable<AuthRespuestaDto> {
    return this.http
      .post<AuthRespuestaDto>(`${environment.apiUrl}/auth/registro`, dto)
      .pipe(tap((respuesta) => this.guardarSesion(respuesta)));
  }

  refrescar(): Observable<AuthRespuestaDto> {
    const refreshToken = this.getRefreshToken();
    return this.http
      .post<AuthRespuestaDto>(`${environment.apiUrl}/auth/refresh`, { refreshToken })
      .pipe(tap((respuesta) => this.guardarSesion(respuesta)));
  }

  logout(): void {
    const refreshToken = this.getRefreshToken();
    // Mejor esfuerzo: si la llamada falla (token ya expirado, red caída...) limpiamos
    // la sesión local igualmente, que es lo que de verdad le importa al usuario.
    if (refreshToken) {
      this.http.post(`${environment.apiUrl}/auth/logout`, { refreshToken }).subscribe({
        error: () => {},
      });
    }
    this.limpiarSesion();
  }

  getAccessToken(): string | null {
    return localStorage.getItem(CLAVE_TOKEN);
  }

  getRefreshToken(): string | null {
    return localStorage.getItem(CLAVE_REFRESH_TOKEN);
  }

  private guardarSesion(respuesta: AuthRespuestaDto): void {
    localStorage.setItem(CLAVE_TOKEN, respuesta.token);
    localStorage.setItem(CLAVE_REFRESH_TOKEN, respuesta.refreshToken);
    this.autenticado.set(true);
    this.rol.set(this.leerRolDeToken());
  }

  limpiarSesion(): void {
    localStorage.removeItem(CLAVE_TOKEN);
    localStorage.removeItem(CLAVE_REFRESH_TOKEN);
    this.autenticado.set(false);
    this.rol.set(null);
  }

  private leerRolDeToken(): Rol | null {
    const token = this.getAccessToken();
    if (!token) return null;
    try {
      const payload = JSON.parse(atob(token.split('.')[1])) as PayloadToken;
      return payload[CLAIM_ROL] ?? null;
    } catch {
      return null;
    }
  }
}
