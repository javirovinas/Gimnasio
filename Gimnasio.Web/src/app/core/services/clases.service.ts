import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ActualizarClaseDto, ClaseResumenDto, CrearClaseDto } from '../models/clase.models';
import { MensajeDto } from '../models/reserva.models';

@Injectable({ providedIn: 'root' })
export class ClasesService {
  constructor(private readonly http: HttpClient) {}

  calendario(fechaInicio: string, fechaFin: string): Observable<ClaseResumenDto[]> {
    return this.http.get<ClaseResumenDto[]>(`${environment.apiUrl}/clases/calendario`, {
      params: { fechaInicio, fechaFin },
    });
  }

  listar(soloFuturas = true): Observable<ClaseResumenDto[]> {
    return this.http.get<ClaseResumenDto[]>(`${environment.apiUrl}/clases`, {
      params: { soloFuturas },
    });
  }

  crear(dto: CrearClaseDto): Observable<ClaseResumenDto> {
    return this.http.post<ClaseResumenDto>(`${environment.apiUrl}/clases`, dto);
  }

  actualizar(id: number, dto: ActualizarClaseDto): Observable<MensajeDto> {
    return this.http.put<MensajeDto>(`${environment.apiUrl}/clases/${id}`, dto);
  }

  eliminar(id: number): Observable<MensajeDto> {
    return this.http.delete<MensajeDto>(`${environment.apiUrl}/clases/${id}`);
  }
}
