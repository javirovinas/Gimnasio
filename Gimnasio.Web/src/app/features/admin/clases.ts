import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ClasesService } from '../../core/services/clases.service';
import { UsuariosService } from '../../core/services/usuarios.service';
import { ClaseResumenDto } from '../../core/models/clase.models';
import { PerfilUsuarioDto } from '../../core/models/usuario.models';
import { fechaLocalIso } from '../../core/utils/fecha.util';

@Component({
  imports: [DatePipe, FormsModule],
  selector: 'app-admin-clases',
  styleUrl: './clases.scss',
  templateUrl: './clases.html',
})
export class AdminClases implements OnInit {
  readonly clases = signal<ClaseResumenDto[]>([]);
  readonly profesores = signal<PerfilUsuarioDto[]>([]);
  readonly cargando = signal(true);
  readonly guardando = signal(false);
  readonly mensaje = signal<string | null>(null);
  readonly editandoId = signal<number | null>(null);

  fecha = '';
  hora = '';
  duracionMinutos = 60;
  aforoMaximo = 5;
  profesorIdsSeleccionados: number[] = [];

  constructor(
    private readonly clasesService: ClasesService,
    private readonly usuariosService: UsuariosService,
  ) {}

  ngOnInit(): void {
    this.cargarClases();
    this.usuariosService.listar('Profesor').subscribe((profesores) => this.profesores.set(profesores));
  }

  private cargarClases(): void {
    this.cargando.set(true);
    const ahora = new Date();
    const dentroDeUnMes = new Date();
    dentroDeUnMes.setDate(ahora.getDate() + 30);

    this.clasesService.calendario(fechaLocalIso(ahora), fechaLocalIso(dentroDeUnMes)).subscribe({
      next: (clases) => {
        this.clases.set(clases);
        this.cargando.set(false);
      },
      error: () => this.cargando.set(false),
    });
  }

  editar(clase: ClaseResumenDto): void {
    this.editandoId.set(clase.id);
    const fechaHora = new Date(clase.fechaHora);
    this.fecha = fechaLocalIso(fechaHora).slice(0, 10);
    this.hora = fechaLocalIso(fechaHora).slice(11, 16);
    this.duracionMinutos = clase.duracionMinutos;
    this.aforoMaximo = clase.aforoMaximo;
    this.profesorIdsSeleccionados = clase.profesores.map((p) => p.id);
  }

  cancelarEdicion(): void {
    this.editandoId.set(null);
    this.fecha = '';
    this.hora = '';
    this.duracionMinutos = 60;
    this.aforoMaximo = 5;
    this.profesorIdsSeleccionados = [];
  }

  guardar(): void {
    if (!this.fecha || !this.hora) return;

    this.guardando.set(true);
    this.mensaje.set(null);
    const fechaHora = `${this.fecha}T${this.hora}:00`;
    const idEditando = this.editandoId();

    const datos = {
      fechaHora,
      aforoMaximo: this.aforoMaximo,
      duracionMinutos: this.duracionMinutos,
      profesorIds: this.profesorIdsSeleccionados,
    };
    const alTerminar = () => {
      this.mensaje.set(idEditando == null ? 'Clase creada' : 'Clase actualizada');
      this.guardando.set(false);
      this.cancelarEdicion();
      this.cargarClases();
    };
    const alFallar = (err: { error?: { mensaje?: string } }) => {
      this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido guardar la clase');
      this.guardando.set(false);
    };

    if (idEditando == null) {
      this.clasesService.crear(datos).subscribe({ next: alTerminar, error: alFallar });
    } else {
      this.clasesService.actualizar(idEditando, datos).subscribe({ next: alTerminar, error: alFallar });
    }
  }

  eliminar(clase: ClaseResumenDto): void {
    const cuando = new Date(clase.fechaHora).toLocaleString('es', { dateStyle: 'full', timeStyle: 'short' });
    if (!confirm(`¿Eliminar la clase del ${cuando}? No se puede deshacer.`)) return;
    this.mensaje.set(null);
    this.clasesService.eliminar(clase.id).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.cargarClases();
      },
      error: (err) => this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido eliminar la clase'),
    });
  }
}
