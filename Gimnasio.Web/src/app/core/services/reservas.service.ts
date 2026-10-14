import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { MensajeDto, ReservaResumenDto } from '../models/reserva.models';

@Injectable({ providedIn: 'root' })
export class ReservasService {
  constructor(private readonly http: HttpClient) {}

  misReservas(): Observable<ReservaResumenDto[]> {
    return this.http.get<ReservaResumenDto[]>(`${environment.apiUrl}/reservas/mis-reservas`);
  }

  porUsuario(usuarioId: number): Observable<ReservaResumenDto[]> {
    return this.http.get<ReservaResumenDto[]>(`${environment.apiUrl}/reservas/usuario/${usuarioId}`);
  }

  crear(claseId: number): Observable<MensajeDto> {
    return this.http.post<MensajeDto>(`${environment.apiUrl}/reservas`, { claseId });
  }

  cancelar(reservaId: number): Observable<MensajeDto> {
    return this.http.post<MensajeDto>(`${environment.apiUrl}/reservas/${reservaId}/cancelar`, {});
  }
}
