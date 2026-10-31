import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ReservasService } from '../core/services/reservas.service';
import { ReservaResumenDto } from '../core/models/reserva.models';
import { ETIQUETA_CREDITO_USADO, ETIQUETA_ESTADO_RESERVA } from '../core/utils/etiquetas';

@Component({
  imports: [DatePipe],
  selector: 'app-mis-reservas',
  styleUrl: './mis-reservas.scss',
  templateUrl: './mis-reservas.html',
})
export class MisReservas implements OnInit {
  readonly reservas = signal<ReservaResumenDto[]>([]);
  readonly cargando = signal(true);
  readonly mensaje = signal<string | null>(null);
  readonly cancelandoId = signal<number | null>(null);
  readonly etiquetaEstado = ETIQUETA_ESTADO_RESERVA;
  readonly etiquetaCredito = ETIQUETA_CREDITO_USADO;

  constructor(private readonly reservasService: ReservasService) {}

  ngOnInit(): void {
    this.cargar();
  }

  private cargar(): void {
    this.cargando.set(true);
    this.reservasService.misReservas().subscribe({
      next: (reservas) => {
        this.reservas.set(reservas);
        this.cargando.set(false);
      },
      error: () => this.cargando.set(false),
    });
  }

  cancelar(reserva: ReservaResumenDto): void {
    this.mensaje.set(null);
    this.cancelandoId.set(reserva.id);

    this.reservasService.cancelar(reserva.id).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.cancelandoId.set(null);
        this.cargar();
      },
      error: (err) => {
        this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido cancelar la reserva');
        this.cancelandoId.set(null);
      },
    });
  }

  claseEstado(reserva: ReservaResumenDto): string {
    if (reserva.estadoReserva === 'Activa') return 'activa';
    if (reserva.estadoReserva === 'Penalizada') return 'penalizada';
    return 'cancelada';
  }
}
