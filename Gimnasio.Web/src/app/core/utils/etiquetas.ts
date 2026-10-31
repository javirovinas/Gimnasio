import { NombreMembresia } from '../models/membresia.models';
import { EstadoReserva, TipoCreditoUsado } from '../models/reserva.models';

// Textos para mostrar los enums de la API (mismos que los [Description] del backend).

export const ETIQUETA_MEMBRESIA: Record<NombreMembresia, string> = {
  MemIlimitada: 'Ilimitada',
  MemBasic: 'Básica',
  MemFit: 'Fit',
  MemPro: 'Pro',
  MemIntensivo: 'Intensiva',
  BonoBasic: 'Bono Básico',
  BonoFit: 'Bono Fit',
  BonoPro: 'Bono Pro',
  BonoSuperFit: 'Bono Súper Fit',
};

export const ETIQUETA_ESTADO_RESERVA: Record<EstadoReserva, string> = {
  Activa: 'Activa',
  Cancelada_A_Tiempo: 'Cancelada a tiempo',
  Cancelada_Tarde: 'Cancelada tarde',
  Penalizada: 'Penalizada',
};

/** Clase CSS de `.etiqueta-estado` para el estado de una reserva. */
export function claseEstadoReserva(estado: EstadoReserva): string {
  if (estado === 'Activa') return 'activa';
  if (estado === 'Penalizada') return 'penalizada';
  return 'cancelada';
}

export const ETIQUETA_CREDITO_USADO: Record<TipoCreditoUsado, string> = {
  Ninguno: '—',
  Ilimitada: 'Membresía ilimitada',
  Membresia: 'Membresía',
  Bono: 'Bono',
};
