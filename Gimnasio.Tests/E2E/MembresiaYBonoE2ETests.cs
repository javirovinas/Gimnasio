using System.Net;
using Gimnasio.Dtos;
using Gimnasio.Enums;

namespace Gimnasio.Tests.E2E;

/// <summary>Altas, ediciones y la cola membresía/bono vistas desde la API.</summary>
[Collection(ColeccionApi.Nombre)]
public class MembresiaYBonoE2ETests
{
    private readonly ApiFixture _api;

    public MembresiaYBonoE2ETests(ApiFixture api) => _api = api;

    [Fact]
    public async Task Crud_de_membresia()
    {
        var socio = await _api.RegistrarAsync("crudmemb");
        var membresia = await _api.DarMembresiaAsync(socio.UsuarioId, creditos: 10);
        Assert.False(membresia.EnEspera);
        Assert.Equal(10, membresia.CreditosDisponibles);

        var segunda = await _api.Admin.PostJsonAsync("/api/membresias", new
        {
            usuarioId = socio.UsuarioId,
            nombreMembresia = "MemPro",
            esIlimitada = false,
            creditosTotalesPeriodo = 12,
            fechaInicioPeriodo = ApiFixture.Fecha(DateTime.Now),
            fechaFinPeriodo = ApiFixture.Fecha(DateTime.Now.AddDays(30))
        });
        Assert.Equal(HttpStatusCode.BadRequest, segunda.StatusCode);

        var editar = await _api.Profesor.PutJsonAsync($"/api/membresias/{membresia.Id}", new { creditosDisponibles = 6, nombreMembresia = "MemPro" });
        var editada = await socio.GetJsonAsync<MembresiaResumenDto>($"/api/membresias/usuario/{socio.UsuarioId}");
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal(6, editada.CreditosDisponibles);
        Assert.Equal(Models.NombreMembresia.MemPro, editada.NombreMembresia);

        var fechasInvertidas = await _api.Admin.PutJsonAsync($"/api/membresias/{membresia.Id}", new
        {
            fechaFinPeriodo = ApiFixture.Fecha(editada.FechaInicioPeriodo.AddDays(-1))
        });
        Assert.Equal(HttpStatusCode.BadRequest, fechasInvertidas.StatusCode);

        var borrar = await _api.Admin.DeleteAsync($"/api/membresias/{membresia.Id}");
        Assert.Equal(HttpStatusCode.OK, borrar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await socio.GetAsync($"/api/membresias/usuario/{socio.UsuarioId}")).StatusCode);
    }

    [Fact]
    public async Task Crud_de_bono_y_validacion()
    {
        var socio = await _api.RegistrarAsync("crudbono");

        var sinSesiones = await _api.Admin.PostJsonAsync("/api/bonos", new
        {
            usuarioId = socio.UsuarioId,
            sesionesDisponibles = 0,
            fechaCaducidad = ApiFixture.Fecha(DateTime.Now.AddDays(30))
        });
        var usuarioInexistente = await _api.Admin.PostJsonAsync("/api/bonos", new
        {
            usuarioId = 999999,
            sesionesDisponibles = 5,
            fechaCaducidad = ApiFixture.Fecha(DateTime.Now.AddDays(30))
        });
        Assert.Equal(HttpStatusCode.BadRequest, sinSesiones.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, usuarioInexistente.StatusCode);

        var bono = await _api.DarBonoAsync(socio.UsuarioId, 5);
        var editar = await _api.Admin.PutJsonAsync($"/api/bonos/{bono.Id}", new { sesionesDisponibles = 9 });
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal(9, Assert.Single(await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos")).SesionesDisponibles);

        var borrar = await _api.Admin.DeleteAsync($"/api/bonos/{bono.Id}");
        Assert.Equal(HttpStatusCode.OK, borrar.StatusCode);
        Assert.Empty(await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos"));
    }

    [Fact]
    public async Task Bono_comprado_con_membresia_espera_y_arranca_al_gastar_el_ultimo_credito()
    {
        var socio = await _api.RegistrarAsync("colamb");
        var clase1 = await _api.CrearClaseAsync(DateTime.Now.AddDays(2));
        var clase2 = await _api.CrearClaseAsync(DateTime.Now.AddDays(3));
        await _api.DarMembresiaAsync(socio.UsuarioId, creditos: 1);

        var bono = await _api.DarBonoAsync(socio.UsuarioId, 4, diasValidez: 30);
        Assert.True(bono.EnEspera);

        await socio.ReservarAsync(clase1.Id);
        var bonoTrasPrimera = Assert.Single(await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos"));
        Assert.False(bonoTrasPrimera.EnEspera);
        Assert.Equal(4, bonoTrasPrimera.SesionesDisponibles);
        // La validez de 30 días cuenta desde que arranca, no desde la compra.
        Assert.True(bonoTrasPrimera.FechaCaducidad >= bono.FechaCaducidad);

        await socio.ReservarAsync(clase2.Id);
        var reservas = await socio.GetJsonAsync<List<ReservaResumenDto>>("/api/reservas/mis-reservas");
        Assert.Equal(TipoCreditoUsado.Membresia, reservas.Single(r => r.ClaseId == clase1.Id).TipoCreditoUsado);
        Assert.Equal(TipoCreditoUsado.Bono, reservas.Single(r => r.ClaseId == clase2.Id).TipoCreditoUsado);
        Assert.Equal(3, Assert.Single(await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos")).SesionesDisponibles);
    }

    [Fact]
    public async Task Membresia_contratada_con_bono_espera_y_arranca_al_agotar_el_bono()
    {
        var socio = await _api.RegistrarAsync("colabm");
        var clase1 = await _api.CrearClaseAsync(DateTime.Now.AddDays(2));
        var clase2 = await _api.CrearClaseAsync(DateTime.Now.AddDays(3));
        await _api.DarBonoAsync(socio.UsuarioId, 1);

        var membresia = await _api.DarMembresiaAsync(socio.UsuarioId, creditos: 8, dias: 30);
        Assert.True(membresia.EnEspera);

        var antes = DateTime.Now.AddSeconds(-5);
        await socio.ReservarAsync(clase1.Id);
        var activa = await socio.GetJsonAsync<MembresiaResumenDto>($"/api/membresias/usuario/{socio.UsuarioId}");
        Assert.False(activa.EnEspera);
        Assert.Equal(8, activa.CreditosDisponibles);
        Assert.True(activa.FechaInicioPeriodo >= antes);
        Assert.Equal(membresia.FechaFinPeriodo - membresia.FechaInicioPeriodo, activa.FechaFinPeriodo - activa.FechaInicioPeriodo);

        await socio.ReservarAsync(clase2.Id);
        var reservas = await socio.GetJsonAsync<List<ReservaResumenDto>>("/api/reservas/mis-reservas");
        Assert.Equal(TipoCreditoUsado.Bono, reservas.Single(r => r.ClaseId == clase1.Id).TipoCreditoUsado);
        Assert.Equal(TipoCreditoUsado.Membresia, reservas.Single(r => r.ClaseId == clase2.Id).TipoCreditoUsado);
    }

    [Fact]
    public async Task Con_ilimitada_el_bono_en_espera_no_se_usa_para_una_segunda_clase_el_mismo_dia()
    {
        var socio = await _api.RegistrarAsync("colailim");
        var dia = DateTime.Today.AddDays(4);
        var manana = await _api.CrearClaseAsync(dia.AddHours(9));
        var tarde = await _api.CrearClaseAsync(dia.AddHours(19));
        await _api.DarMembresiaAsync(socio.UsuarioId, creditos: null);
        var bono = await _api.DarBonoAsync(socio.UsuarioId, 5);
        Assert.True(bono.EnEspera);

        await socio.ReservarAsync(manana.Id);
        var segunda = await socio.ReservarAsync(tarde.Id);

        Assert.Equal(HttpStatusCode.BadRequest, segunda.StatusCode);
        var bonoDespues = Assert.Single(await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos"));
        Assert.True(bonoDespues.EnEspera);
        Assert.Equal(5, bonoDespues.SesionesDisponibles);
    }

    [Fact]
    public async Task Borrar_la_membresia_activa_libera_el_bono_en_espera()
    {
        var socio = await _api.RegistrarAsync("colaborra");
        var membresia = await _api.DarMembresiaAsync(socio.UsuarioId, creditos: 5);
        await _api.DarBonoAsync(socio.UsuarioId, 3);

        await _api.Admin.DeleteAsync($"/api/membresias/{membresia.Id}");

        Assert.False(Assert.Single(await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos")).EnEspera);
    }
}
