import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ActualizarPerfilDto, CambiarRolDto, PerfilUsuarioDto, Rol } from '../models/usuario.models';
import { MensajeDto } from '../models/reserva.models';
import { AuthRespuestaDto, RegistroDto } from '../models/auth.models';

@Injectable({ providedIn: 'root' })
export class UsuariosService {
  constructor(private readonly http: HttpClient) {}

  miPerfil(): Observable<PerfilUsuarioDto> {
    return this.http.get<PerfilUsuarioDto>(`${environment.apiUrl}/usuarios/me`);
  }

  actualizarMiPerfil(dto: ActualizarPerfilDto): Observable<MensajeDto> {
    return this.http.put<MensajeDto>(`${environment.apiUrl}/usuarios/me`, dto);
  }

  listar(rol?: Rol): Observable<PerfilUsuarioDto[]> {
    return this.http.get<PerfilUsuarioDto[]>(`${environment.apiUrl}/usuarios`, {
      params: rol ? { rol } : {},
    });
  }

  obtener(id: number): Observable<PerfilUsuarioDto> {
    return this.http.get<PerfilUsuarioDto>(`${environment.apiUrl}/usuarios/${id}`);
  }

  /**
   * Alta de un cliente hecha por Admin/Profesor desde "Clientes". Reutiliza el endpoint
   * de autoregistro (es [AllowAnonymous], no necesita el token del gestor), pero
   * OJO: la respuesta trae un token+refreshToken del cliente recién creado — no hay que
   * guardarlos en localStorage ni pasar por AuthService, o se cerraría la sesión del gestor.
   */
  crearCliente(dto: RegistroDto): Observable<AuthRespuestaDto> {
    return this.http.post<AuthRespuestaDto>(`${environment.apiUrl}/auth/registro`, dto);
  }

  actualizarPerfil(id: number, dto: ActualizarPerfilDto): Observable<MensajeDto> {
    return this.http.put<MensajeDto>(`${environment.apiUrl}/usuarios/${id}`, dto);
  }

  eliminar(id: number): Observable<MensajeDto> {
    return this.http.delete<MensajeDto>(`${environment.apiUrl}/usuarios/${id}`);
  }

  cambiarRol(id: number, dto: CambiarRolDto): Observable<MensajeDto> {
    return this.http.put<MensajeDto>(`${environment.apiUrl}/usuarios/${id}/rol`, dto);
  }
}
