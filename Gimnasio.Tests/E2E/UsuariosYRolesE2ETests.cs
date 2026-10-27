using System.Net;
using Gimnasio.Dtos;

namespace Gimnasio.Tests.E2E;

[Collection(ColeccionApi.Nombre)]
public class UsuariosYRolesE2ETests
{
    private readonly ApiFixture _api;

    public UsuariosYRolesE2ETests(ApiFixture api) => _api = api;

    [Fact]
    public async Task Socio_ve_y_edita_su_perfil()
    {
        var socio = await _api.RegistrarAsync("perfil");

        var editar = await socio.PutJsonAsync("/api/usuarios/me", new { nombre = "Nombre Nuevo", telefono = "611222333" });
        var perfil = await socio.GetJsonAsync<PerfilUsuarioDto>("/api/usuarios/me");

        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal("Nombre Nuevo", perfil.Nombre);
        Assert.Equal("611222333", perfil.Telefono);
        Assert.Equal(socio.Email, perfil.Email);
    }

    [Fact]
    public async Task Socio_no_accede_a_rutas_de_gestion()
    {
        var socio = await _api.RegistrarAsync("sinpermiso");
        var otro = await _api.RegistrarAsync("otro");

        Assert.Equal(HttpStatusCode.Forbidden, (await socio.GetAsync("/api/usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.GetAsync($"/api/usuarios/{otro.UsuarioId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.GetAsync($"/api/reservas/usuario/{otro.UsuarioId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.GetAsync($"/api/bonos/usuario/{otro.UsuarioId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.GetAsync($"/api/membresias/usuario/{otro.UsuarioId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.PostJsonAsync("/api/clases", new
        {
            fechaHora = ApiFixture.Fecha(DateTime.Now.AddDays(3)),
            aforoMaximo = 5,
            profesorIds = new[] { _api.Profesor.UsuarioId }
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.PostJsonAsync("/api/bonos", new
        {
            usuarioId = socio.UsuarioId,
            sesionesDisponibles = 10,
            fechaCaducidad = ApiFixture.Fecha(DateTime.Now.AddDays(30))
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.PutJsonAsync($"/api/usuarios/{socio.UsuarioId}/rol", new { rol = "Admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await socio.DeleteAsync($"/api/usuarios/{otro.UsuarioId}")).StatusCode);
    }

    [Fact]
    public async Task Socio_consulta_su_propia_membresia_y_bonos()
    {
        var socio = await _api.RegistrarAsync("propio");

        var sinMembresia = await socio.GetAsync($"/api/membresias/usuario/{socio.UsuarioId}");
        Assert.Equal(HttpStatusCode.NotFound, sinMembresia.StatusCode);

        await _api.DarBonoAsync(socio.UsuarioId, 4);
        var porUsuario = await socio.GetJsonAsync<List<BonoResumenDto>>($"/api/bonos/usuario/{socio.UsuarioId}");
        var misBonos = await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos");

        Assert.Equal(4, Assert.Single(porUsuario).SesionesDisponibles);
        Assert.Single(misBonos);
    }

    [Fact]
    public async Task Profesor_gestiona_clientes_pero_no_cambia_roles()
    {
        var socio = await _api.RegistrarAsync("gestionado");

        var listado = await _api.Profesor.GetJsonAsync<List<PerfilUsuarioDto>>("/api/usuarios");
        var profesores = await _api.Profesor.GetJsonAsync<List<PerfilUsuarioDto>>("/api/usuarios?rol=Profesor");
        var editar = await _api.Profesor.PutJsonAsync($"/api/usuarios/{socio.UsuarioId}", new { nombre = "Editado por profe" });
        var detalle = await _api.Profesor.GetJsonAsync<PerfilUsuarioDto>($"/api/usuarios/{socio.UsuarioId}");
        var cambiarRol = await _api.Profesor.PutJsonAsync($"/api/usuarios/{socio.UsuarioId}/rol", new { rol = "Profesor" });

        Assert.Contains(listado, u => u.Id == socio.UsuarioId);
        Assert.Contains(profesores, u => u.Id == _api.Profesor.UsuarioId);
        Assert.DoesNotContain(profesores, u => u.Id == socio.UsuarioId);
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal("Editado por profe", detalle.Nombre);
        Assert.Equal(HttpStatusCode.Forbidden, cambiarRol.StatusCode);
    }

    [Fact]
    public async Task Admin_promociona_revoca_y_borra_respetando_las_protecciones()
    {
        var socio = await _api.RegistrarAsync("promo");

        var promocionar = await _api.Admin.PutJsonAsync($"/api/usuarios/{socio.UsuarioId}/rol", new { rol = "Profesor" });
        var borrarProfesor = await _api.Admin.DeleteAsync($"/api/usuarios/{socio.UsuarioId}");
        var revocar = await _api.Admin.PutJsonAsync($"/api/usuarios/{socio.UsuarioId}/rol", new { rol = "Socio" });
        var borrarSocio = await _api.Admin.DeleteAsync($"/api/usuarios/{socio.UsuarioId}");
        var yaNoExiste = await _api.Admin.GetAsync($"/api/usuarios/{socio.UsuarioId}");

        Assert.Equal(HttpStatusCode.OK, promocionar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, borrarProfesor.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revocar.StatusCode);
        Assert.Equal(HttpStatusCode.OK, borrarSocio.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, yaNoExiste.StatusCode);
    }

    [Fact]
    public async Task No_se_puede_quitar_el_rol_al_ultimo_admin_ni_borrar_a_un_profesor()
    {
        var quitarseAdmin = await _api.Admin.PutJsonAsync($"/api/usuarios/{_api.Admin.UsuarioId}/rol", new { rol = "Socio" });
        var borrarProfe = await _api.Admin.DeleteAsync($"/api/usuarios/{_api.Profesor.UsuarioId}");
        var autoborradoAdmin = await _api.Admin.DeleteAsync("/api/usuarios/me");

        Assert.Equal(HttpStatusCode.BadRequest, quitarseAdmin.StatusCode);
        Assert.Contains("último administrador", await quitarseAdmin.MensajeAsync());
        Assert.Equal(HttpStatusCode.BadRequest, borrarProfe.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, autoborradoAdmin.StatusCode);
    }

    [Fact]
    public async Task Socio_borra_su_cuenta_y_ya_no_puede_entrar()
    {
        var socio = await _api.RegistrarAsync("baja");

        var baja = await socio.DeleteAsync("/api/usuarios/me");
        var login = await _api.NuevoHttp().PostAsync("/api/auth/login",
            System.Net.Http.Json.JsonContent.Create(new { email = socio.Email, password = socio.Password }));

        Assert.Equal(HttpStatusCode.OK, baja.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }
}
