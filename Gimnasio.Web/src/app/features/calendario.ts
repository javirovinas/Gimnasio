import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { AuthService } from '../core/services/auth.service';
import { ClasesService } from '../core/services/clases.service';
import { ReservasService } from '../core/services/reservas.service';
import { UsuariosService } from '../core/services/usuarios.service';
import { ClaseResumenDto } from '../core/models/clase.models';
import { PerfilUsuarioDto } from '../core/models/usuario.models';
import { fechaLocalIso } from '../core/utils/fecha.util';

interface DiaCalendario {
  fecha: Date;
  clases: ClaseResumenDto[];
}

@Component({
  imports: [DatePipe, FormsModule],
  selector: 'app-calendario',
  styleUrl: './calendario.scss',
  templateUrl: './calendario.html',
})
export class Calendario implements OnInit {
  readonly dias = signal<DiaCalendario[]>([]);
  readonly cargando = signal(true);
  readonly mensaje = signal<string | null>(null);
  /** Clase sobre la que hay una reserva o cancelación en curso. */
  readonly enCursoId = signal<number | null>(null);
  readonly inicioSemana = signal<Date>(this.lunesDeLaSemana(new Date()));

  /** Solo Admin/Profesor pueden mirar el calendario de otro usuario; para un Socio esto nunca se rellena. */
  readonly usuarios = signal<PerfilUsuarioDto[]>([]);
  usuarioSeleccionadoId: number | 'yo' = 'yo';
  /** Reservas activas del usuario que se está mirando: claseId → reservaId. */
  private readonly reservasActivas = signal(new Map<number, number>());

  constructor(
    readonly authService: AuthService,
    private readonly clasesService: ClasesService,
    private readonly reservasService: ReservasService,
    private readonly usuariosService: UsuariosService,
  ) {}

  ngOnInit(): void {
    this.cargarSemana();

    if (this.authService.rol() === 'Admin' || this.authService.rol() === 'Profesor') {
      this.usuariosService.listar().subscribe((usuarios) => this.usuarios.set(usuarios));
    }
  }

  private lunesDeLaSemana(fecha: Date): Date {
    const copia = new Date(fecha);
    const diaSemana = copia.getDay(); // 0 = domingo ... 6 = sábado
    const offset = diaSemana === 0 ? -6 : 1 - diaSemana;
    copia.setDate(copia.getDate() + offset);
    copia.setHours(0, 0, 0, 0);
    return copia;
  }

  private cargarSemana(): void {
    this.cargando.set(true);
    const inicio = this.inicioSemana();
    const fin = new Date(inicio);
    fin.setDate(inicio.getDate() + 6);
    fin.setHours(23, 59, 59, 0);

    const reservas =
      this.usuarioSeleccionadoId === 'yo'
        ? this.reservasService.misReservas()
        : this.reservasService.porUsuario(this.usuarioSeleccionadoId);

    forkJoin({
      clases: this.clasesService.calendario(fechaLocalIso(inicio), fechaLocalIso(fin)),
      reservas,
    }).subscribe({
      next: ({ clases, reservas }) => {
        this.reservasActivas.set(
          new Map(reservas.filter((r) => r.estadoReserva === 'Activa').map((r) => [r.claseId, r.id])),
        );
        this.agruparPorDia(clases);
        this.cargando.set(false);
      },
      error: () => this.cargando.set(false),
    });
  }

  private agruparPorDia(clases: ClaseResumenDto[]): void {
    const inicio = this.inicioSemana();
    const dias: DiaCalendario[] = [];

    for (let i = 0; i < 7; i++) {
      const fecha = new Date(inicio);
      fecha.setDate(inicio.getDate() + i);

      const clasesDelDia = clases
        .filter((c) => this.esMismoDia(new Date(c.fechaHora), fecha))
        .sort((a, b) => a.fechaHora.localeCompare(b.fechaHora));

      dias.push({ fecha, clases: clasesDelDia });
    }

    this.dias.set(dias);
  }

  private esMismoDia(a: Date, b: Date): boolean {
    return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
  }

  esHoy(fecha: Date): boolean {
    return this.esMismoDia(fecha, new Date());
  }

  semanaAnterior(): void {
    const nueva = new Date(this.inicioSemana());
    nueva.setDate(nueva.getDate() - 7);
    this.inicioSemana.set(nueva);
    this.cargarSemana();
  }

  semanaSiguiente(): void {
    const nueva = new Date(this.inicioSemana());
    nueva.setDate(nueva.getDate() + 7);
    this.inicioSemana.set(nueva);
    this.cargarSemana();
  }

  irAHoy(): void {
    this.inicioSemana.set(this.lunesDeLaSemana(new Date()));
    this.cargarSemana();
  }

  cambiarUsuarioSeleccionado(): void {
    this.mensaje.set(null);
    this.cargarSemana();
  }

  /** true si se está mirando el calendario propio (nadie seleccionado en el desplegable). */
  esMiPropioCalendario(): boolean {
    return this.usuarioSeleccionadoId === 'yo';
  }

  estaReservada(clase: ClaseResumenDto): boolean {
    return this.reservasActivas().has(clase.id);
  }

  reservar(clase: ClaseResumenDto): void {
    this.ejecutar(clase, this.reservasService.crear(clase.id), 'No se ha podido crear la reserva');
  }

  cancelar(clase: ClaseResumenDto): void {
    const reservaId = this.reservasActivas().get(clase.id);
    if (reservaId === undefined) return;
    this.ejecutar(clase, this.reservasService.cancelar(reservaId), 'No se ha podido cancelar la reserva');
  }

  private ejecutar(clase: ClaseResumenDto, peticion: ReturnType<ReservasService['crear']>, errorPorDefecto: string): void {
    this.mensaje.set(null);
    this.enCursoId.set(clase.id);

    peticion.subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.enCursoId.set(null);
        this.cargarSemana();
      },
      error: (err) => {
        this.mensaje.set(err?.error?.mensaje ?? errorPorDefecto);
        this.enCursoId.set(null);
      },
    });
  }
}
