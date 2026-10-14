export interface ProfesorResumenDto {
  id: number;
  nombre: string;
}

export interface ClaseResumenDto {
  id: number;
  fechaHora: string;
  duracionMinutos: number;
  aforoMaximo: number;
  plazasOcupadas: number;
  plazasDisponibles: number;
  profesores: ProfesorResumenDto[];
}

export interface CrearClaseDto {
  fechaHora: string;
  aforoMaximo: number;
  duracionMinutos: number;
  profesorIds: number[];
}

export interface ActualizarClaseDto {
  fechaHora?: string;
  aforoMaximo?: number;
  duracionMinutos?: number;
  profesorIds?: number[];
}
