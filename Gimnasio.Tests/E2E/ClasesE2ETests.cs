using System.Net;
using Gimnasio.Dtos;

namespace Gimnasio.Tests.E2E;

[Collection(ColeccionApi.Nombre)]
public class ClasesE2ETests
{
    private readonly ApiFixture _api;

    public ClasesE2ETests(ApiFixture api) => _api = api;

    [Fact]
    public async Task Profesor_crea_edita_y_borra_una_clase()
    {
        var fecha = DateTime.Today.AddDays(10).AddHours(18);
        var crear = await _api.Profesor.PostJsonAsync("/api/clases", new
        {
            fechaHora = ApiFixture.Fecha(fecha),
            aforoMaximo = 8,
            duracionMinutos = 45,
            profesorIds = new[] { _api.Profesor.UsuarioId }
        });
        Assert.Equal(HttpStatusCode.Created, crear.StatusCode);
        var clase = (await crear.LeerAsync<ClaseResumenDto>())!;
        Assert.Equal(fecha, clase.FechaHora);
        Assert.Equal(45, clase.DuracionMinutos);
        Assert.Equal(8, clase.PlazasDisponibles);
        Assert.Equal(_api.Profesor.UsuarioId, Assert.Single(clase.Profesores).Id);

        var editar = await _api.Profesor.PutJsonAsync($"/api/clases/{clase.Id}", new { aforoMaximo = 12, duracionMinutos = 90 });
        var editada = await _api.Profesor.GetJsonAsync<ClaseResumenDto>($"/api/clases/{clase.Id}");
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal(12, editada.AforoMaximo);
        Assert.Equal(90, editada.DuracionMinutos);

        var borrar = await _api.Profesor.DeleteAsync($"/api/clases/{clase.Id}");
        Assert.Equal(HttpStatusCode.OK, borrar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _api.Profesor.GetAsync($"/api/clases/{clase.Id}")).StatusCode);
    }

    [Fact]
    public async Task Crear_clase_valida_profesores_y_aforo()
    {
        var socio = await _api.RegistrarAsync("noprofe");
        var fecha = ApiFixture.Fecha(DateTime.Now.AddDays(5));

        var sinProfesores = await _api.Admin.PostJsonAsync("/api/clases", new { fechaHora = fecha, aforoMaximo = 5, profesorIds = Array.Empty<int>() });
        var conSocio = await _api.Admin.PostJsonAsync("/api/clases", new { fechaHora = fecha, aforoMaximo = 5, profesorIds = new[] { socio.UsuarioId } });
        var profesorInexistente = await _api.Admin.PostJsonAsync("/api/clases", new { fechaHora = fecha, aforoMaximo = 5, profesorIds = new[] { 999999 } });
        var aforoCero = await _api.Admin.PostJsonAsync("/api/clases", new { fechaHora = fecha, aforoMaximo = 0, profesorIds = new[] { _api.Profesor.UsuarioId } });

        Assert.Equal(HttpStatusCode.BadRequest, sinProfesores.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, conSocio.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, profesorInexistente.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, aforoCero.StatusCode);
    }

    [Fact]
    public async Task Calendario_devuelve_las_clases_del_rango_con_plazas()
    {
        var socio = await _api.RegistrarAsync("calendario");
        var dentro = await _api.CrearClaseAsync(DateTime.Today.AddDays(20).AddHours(10), aforo: 3);
        var fuera = await _api.CrearClaseAsync(DateTime.Today.AddDays(40).AddHours(10));
        await _api.DarBonoAsync(socio.UsuarioId, 1);
        await socio.ReservarAsync(dentro.Id);

        var desde = ApiFixture.Fecha(DateTime.Today.AddDays(19));
        var hasta = ApiFixture.Fecha(DateTime.Today.AddDays(21));
        var clases = await socio.GetJsonAsync<List<ClaseResumenDto>>($"/api/clases/calendario?fechaInicio={desde}&fechaFin={hasta}");

        var clase = Assert.Single(clases, c => c.Id == dentro.Id);
        Assert.DoesNotContain(clases, c => c.Id == fuera.Id);
        Assert.Equal(1, clase.PlazasOcupadas);
        Assert.Equal(2, clase.PlazasDisponibles);
    }

    [Fact]
    public async Task Calendario_con_rango_invertido_devuelve_400()
    {
        var desde = ApiFixture.Fecha(DateTime.Today.AddDays(5));
        var hasta = ApiFixture.Fecha(DateTime.Today);

        var respuesta = await _api.Admin.GetAsync($"/api/clases/calendario?fechaInicio={desde}&fechaFin={hasta}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }
}
