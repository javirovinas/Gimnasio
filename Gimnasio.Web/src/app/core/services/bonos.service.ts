import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { BonoResumenDto, CrearBonoDto } from '../models/bono.models';
import { MensajeDto } from '../models/reserva.models';

@Injectable({ providedIn: 'root' })
export class BonosService {
  constructor(private readonly http: HttpClient) {}

  misBonos(): Observable<BonoResumenDto[]> {
    return this.http.get<BonoResumenDto[]>(`${environment.apiUrl}/bonos/mis-bonos`);
  }

  porUsuario(usuarioId: number): Observable<BonoResumenDto[]> {
    return this.http.get<BonoResumenDto[]>(`${environment.apiUrl}/bonos/usuario/${usuarioId}`);
  }

  crear(dto: CrearBonoDto): Observable<BonoResumenDto> {
    return this.http.post<BonoResumenDto>(`${environment.apiUrl}/bonos`, dto);
  }

  eliminar(id: number): Observable<MensajeDto> {
    return this.http.delete<MensajeDto>(`${environment.apiUrl}/bonos/${id}`);
  }
}
