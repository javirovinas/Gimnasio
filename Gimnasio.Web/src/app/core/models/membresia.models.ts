export type NombreMembresia =
  | 'MemIlimitada' | 'MemBasic' | 'MemFit' | 'MemPro' | 'MemIntensivo'
  | 'BonoBasic' | 'BonoFit' | 'BonoPro' | 'BonoSuperFit';

export interface MembresiaResumenDto {
  id: number;
  usuarioId: number;
  esIlimitada: boolean;
  nombreMembresia: NombreMembresia;
  creditosTotalesPeriodo: number | null;
  creditosDisponibles: number | null;
  fechaInicioPeriodo: string;
  fechaFinPeriodo: string;
  /** Contratada con un bono vigente: su periodo arrancará cuando se agote el bono (fechas provisionales). */
  enEspera: boolean;
  /** Solo en la actual: membresía ya pagada que empezará cuando acabe el periodo de la actual. */
  renovacion?: MembresiaResumenDto | null;
}

export interface CrearMembresiaDto {
  usuarioId: number;
  nombreMembresia: NombreMembresia;
  esIlimitada: boolean;
  creditosTotalesPeriodo?: number;
  fechaInicioPeriodo: string;
  fechaFinPeriodo: string;
}

export interface ActualizarMembresiaDto {
  nombreMembresia?: NombreMembresia;
  esIlimitada?: boolean;
  creditosTotalesPeriodo?: number;
  creditosDisponibles?: number;
  fechaInicioPeriodo?: string;
  fechaFinPeriodo?: string;
}
