import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ClasesService } from '../core/services/clases.service';
import { ReservasService } from '../core/services/reservas.service';
import { ClaseResumenDto } from '../core/models/clase.models';
import { fechaLocalIso } from '../core/utils/fecha.util';

@Component({
  imports: [DatePipe],
  selector: 'app-calendario',
  styleUrl: './calendario.scss',
  templateUrl: './calendario.html',
})
export class Calendario implements OnInit {
  readonly clases = signal<ClaseResumenDto[]>([]);
  readonly cargando = signal(true);
  readonly mensaje = signal<string | null>(null);
  readonly reservandoId = signal<number | null>(null);

  constructor(
    private readonly clasesService: ClasesService,
    private readonly reservasService: ReservasService,
  ) {}

  ngOnInit(): void {
    this.cargarCalendario();
  }

  private cargarCalendario(): void {
    this.cargando.set(true);
    const ahora = new Date();
    const dentroDeDosSemanas = new Date();
    dentroDeDosSemanas.setDate(ahora.getDate() + 14);

    this.clasesService.calendario(fechaLocalIso(ahora), fechaLocalIso(dentroDeDosSemanas)).subscribe({
      next: (clases) => {
        this.clases.set(clases);
        this.cargando.set(false);
      },
      error: () => {
        this.cargando.set(false);
      },
    });
  }

  reservar(clase: ClaseResumenDto): void {
    this.mensaje.set(null);
    this.reservandoId.set(clase.id);

    this.reservasService.crear(clase.id).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.reservandoId.set(null);
        this.cargarCalendario();
      },
      error: (err) => {
        this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido crear la reserva');
        this.reservandoId.set(null);
      },
    });
  }
}
