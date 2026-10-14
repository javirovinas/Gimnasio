import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ActualizarMembresiaDto, CrearMembresiaDto, MembresiaResumenDto } from '../models/membresia.models';
import { MensajeDto } from '../models/reserva.models';

@Injectable({ providedIn: 'root' })
export class MembresiasService {
  constructor(private readonly http: HttpClient) {}

  porUsuario(usuarioId: number): Observable<MembresiaResumenDto> {
    return this.http.get<MembresiaResumenDto>(`${environment.apiUrl}/membresias/usuario/${usuarioId}`);
  }

  crear(dto: CrearMembresiaDto): Observable<MembresiaResumenDto> {
    return this.http.post<MembresiaResumenDto>(`${environment.apiUrl}/membresias`, dto);
  }

  actualizar(id: number, dto: ActualizarMembresiaDto): Observable<MensajeDto> {
    return this.http.put<MensajeDto>(`${environment.apiUrl}/membresias/${id}`, dto);
  }

  eliminar(id: number): Observable<MensajeDto> {
    return this.http.delete<MensajeDto>(`${environment.apiUrl}/membresias/${id}`);
  }
}
