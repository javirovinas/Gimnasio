import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BonosService } from '../core/services/bonos.service';
import { UsuariosService } from '../core/services/usuarios.service';
import { BonoResumenDto } from '../core/models/bono.models';
import { PerfilUsuarioDto } from '../core/models/usuario.models';

@Component({
  imports: [DatePipe, FormsModule],
  selector: 'app-perfil',
  styleUrl: './perfil.scss',
  templateUrl: './perfil.html',
})
export class Perfil implements OnInit {
  readonly perfil = signal<PerfilUsuarioDto | null>(null);
  readonly bonos = signal<BonoResumenDto[]>([]);
  readonly cargando = signal(true);
  readonly guardando = signal(false);
  readonly mensaje = signal<string | null>(null);
  readonly editando = signal(false);

  nombre = '';
  telefono = '';

  constructor(
    private readonly usuariosService: UsuariosService,
    private readonly bonosService: BonosService,
  ) {}

  ngOnInit(): void {
    this.usuariosService.miPerfil().subscribe({
      next: (perfil) => {
        this.perfil.set(perfil);
        this.nombre = perfil.nombre;
        this.telefono = perfil.telefono ?? '';
        this.cargando.set(false);
      },
      error: () => this.cargando.set(false),
    });
    this.bonosService.misBonos().subscribe((bonos) => this.bonos.set(bonos));
  }

  guardar(): void {
    this.guardando.set(true);
    this.mensaje.set(null);

    this.usuariosService.actualizarMiPerfil({ nombre: this.nombre, telefono: this.telefono }).subscribe({
      next: (respuesta) => {
        this.mensaje.set(respuesta.mensaje);
        this.guardando.set(false);
        this.editando.set(false);
        const actual = this.perfil();
        if (actual) this.perfil.set({ ...actual, nombre: this.nombre, telefono: this.telefono || null });
      },
      error: (err) => {
        this.mensaje.set(err?.error?.mensaje ?? 'No se ha podido guardar el perfil');
        this.guardando.set(false);
      },
    });
  }
}
