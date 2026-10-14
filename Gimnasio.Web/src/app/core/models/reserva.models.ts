export type EstadoReserva = 'Activa' | 'Cancelada_A_Tiempo' | 'Cancelada_Tarde' | 'Penalizada';
export type TipoCreditoUsado = 'Ninguno' | 'Ilimitada' | 'Membresia' | 'Bono';

export interface ReservaResumenDto {
  id: number;
  claseId: number;
  fechaClase: string;
  fechaReserva: string;
  tipoCreditoUsado: TipoCreditoUsado;
  estadoReserva: EstadoReserva;
}

export interface CrearReservaDto {
  claseId: number;
}

export interface MensajeDto {
  mensaje: string;
}
