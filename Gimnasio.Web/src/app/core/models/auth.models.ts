export interface RegistroDto {
  matricula: string;
  nombre: string;
  telefono?: string;
  email: string;
  password: string;
}

export interface LoginDto {
  email: string;
  password: string;
}

export interface AuthRespuestaDto {
  token: string;
  expiraEn: string;
  refreshToken: string;
}
