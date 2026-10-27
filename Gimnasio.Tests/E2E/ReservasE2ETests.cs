using System.Net;
using Gimnasio.Dtos;
using Gimnasio.Enums;

namespace Gimnasio.Tests.E2E;

[Collection(ColeccionApi.Nombre)]
public class ReservasE2ETests
{
    private readonly ApiFixture _api;

    public ReservasE2ETests(ApiFixture api) => _api = api;

    private async Task<int> SesionesAsync(ClienteApi socio) =>
        (await socio.GetJsonAsync<List<BonoResumenDto>>("/api/bonos/mis-bonos")).Sum(b => b.SesionesDisponibles);

    private async Task<ReservaResumenDto> UnicaReservaAsync(ClienteApi socio) =>
        Assert.Single(await socio.GetJsonAsync<List<ReservaResumenDto>>("/api/reservas/mis-reservas"));

    [Fact]
    public async Task Reservar_con_bono_descuenta_una_sesion_y_ocupa_plaza()
    {
        var socio = await _api.RegistrarAsync("resbono");
        var clase = await _api.CrearClaseAsync(DateTime.Now.AddDays(2));
        await _api.DarBonoAsync(socio.UsuarioId, 3);

        var reservar = await socio.ReservarAsync(clase.Id);

        Assert.Equal(HttpStatusCode.OK, reservar.StatusCode);
        var reserva = await UnicaReservaAsync(socio);
        Assert.Equal(clase.Id, reserva.ClaseId);
        Assert.Equal(TipoCreditoUsado.Bono, reserva.TipoCreditoUsado);
        Assert.Equal(EstadoReserva.Activa, reserva.EstadoReserva);
        Assert.Equal(2, await SesionesAsync(socio));
        Assert.Equal(1, (await socio.GetJsonAsync<ClaseResumenDto>($"/api/clases/{clase.Id}")).PlazasOcupadas);
    }

    [Fact]
    public async Task Reservar_con_membresia_descuenta_un_credito()
    {
        var socio = await _api.RegistrarAsync("resmemb");
        var clase = await _api.CrearClaseAsync(DateTime.Now.AddDays(2));
        await _api.DarMembresiaAsync(socio.UsuarioId, creditos: 8);

        await socio.ReservarAsync(clase.Id);

        Assert.Equal(TipoCreditoUsado.Membresia, (await UnicaReservaAsync(socio)).TipoCreditoUsado);
        var membresia = await socio.GetJsonAsync<MembresiaResumenDto>($"/api/membresias/usuario/{socio.UsuarioId}");
        Assert.Equal(7, membresia.CreditosDisponibles);
    }

    [Fact]
    public async Task Rechaza_reserva_duplicada_sin_credito_y_clase_inexistente()
    {
        var socio = await _api.RegistrarAsync("rechazos");
        var sinCredito = await _api.RegistrarAsync("sincredito");
        var clase = await _api.CrearClaseAsync(DateTime.Now.AddDays(2));
        await _api.DarBonoAsync(socio.UsuarioId, 5);

        await socio.ReservarAsync(clase.Id);
        var duplicada = await socio.ReservarAsync(clase.Id);
        var noCredito = await sinCredito.ReservarAsync(clase.Id);
        var inexistente = await socio.ReservarAsync(999999);

        Assert.Equal(HttpStatusCode.BadRequest, duplicada.StatusCode);
        Assert.Contains("ya tiene una reserva activa", await duplicada.MensajeAsync());
        Assert.Equal(HttpStatusCode.BadRequest, noCredito.StatusCode);
        Assert.Contains("No tienes créditos", await noCredito.MensajeAsync());
        Assert.Equal(HttpStatusCode.BadRequest, inexistente.StatusCode);
        Assert.Equal(4, await SesionesAsync(socio));
    }

    [Fact]
    public async Task Clase_llena_rechaza_la_siguiente_reserva()
    {
        var primero = await _api.RegistrarAsync("lleno1");
        var segundo = await _api.RegistrarAsync("lleno2");
        var clase = await _api.CrearClaseAsync(DateTime.Now.AddDays(2), aforo: 1);
        await _api.DarBonoAsync(primero.UsuarioId, 2);
        await _api.DarBonoAsync(segundo.UsuarioId, 2);

        var ok = await primero.ReservarAsync(clase.Id);
        var llena = await segundo.ReservarAsync(clase.Id);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, llena.StatusCode);
        Assert.Contains("Clase llena", await llena.MensajeAsync());
        Assert.Equal(2, await SesionesAsync(segundo));
    }

    [Fact]
    public async Task Membresia_ilimitada_permite_solo_una_clase_por_dia()
    {
        var socio = await _api.RegistrarAsync("ilimitada");
        var dia = DateTime.Today.AddDays(3);
        var manana = await _api.CrearClaseAsync(dia.AddHours(10));
        var tarde = await _api.CrearClaseAsync(dia.AddHours(18));
        var otroDia = await _api.CrearClaseAsync(dia.AddDays(1).AddHours(10));
        await _api.DarMembresiaAsync(socio.UsuarioId, creditos: null);

        var primera = await socio.ReservarAsync(manana.Id);
        var mismoDia = await socio.ReservarAsync(tarde.Id);
        var siguienteDia = await socio.ReservarAsync(otroDia.Id);

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, mismoDia.StatusCode);
        Assert.Contains("una clase por día", await mismoDia.MensajeAsync());
        Assert.Equal(HttpStatusCode.OK, siguienteDia.StatusCode);
    }

    [Theory]
    [InlineData(48, EstadoReserva.Cancelada_A_Tiempo, 3)]
    [InlineData(2, EstadoReserva.Cancelada_Tarde, 3)]
    [InlineData(0.17, EstadoReserva.Penalizada, 2)]
    public async Task Cancelar_aplica_la_politica_segun_la_antelacion(double horasAntes, EstadoReserva estadoEsperado, int sesionesFinales)
    {
        var socio = await _api.RegistrarAsync("cancela");
        var clase = await _api.CrearClaseAsync(DateTime.Now.AddHours(horasAntes));
        await _api.DarBonoAsync(socio.UsuarioId, 3);
        await socio.ReservarAsync(clase.Id);
        var reserva = await UnicaReservaAsync(socio);

        var cancelar = await socio.CancelarAsync(reserva.Id);

        Assert.Equal(HttpStatusCode.OK, cancelar.StatusCode);
        Assert.Equal(estadoEsperado, (await UnicaReservaAsync(socio)).EstadoReserva);
        Assert.Equal(sesionesFinales, await SesionesAsync(socio));
        Assert.Equal(0, (await socio.GetJsonAsync<ClaseResumenDto>($"/api/clases/{clase.Id}")).PlazasOcupadas);
    }

    [Fact]
    public async Task No_se_cancela_dos_veces_ni_la_reserva_de_otro_socio()
    {
        var socio = await _api.RegistrarAsync("dueno");
        var intruso = await _api.RegistrarAsync("intruso");
        var clase = await _api.CrearClaseAsync(DateTime.Now.AddDays(2));
        await _api.DarBonoAsync(socio.UsuarioId, 2);
        await socio.ReservarAsync(clase.Id);
        var reserva = await UnicaReservaAsync(socio);

        var ajena = await intruso.CancelarAsync(reserva.Id);
        var propia = await socio.CancelarAsync(reserva.Id);
        var otraVez = await socio.CancelarAsync(reserva.Id);

        Assert.Equal(HttpStatusCode.BadRequest, ajena.StatusCode);
        Assert.Contains("no es tuya", await ajena.MensajeAsync());
        Assert.Equal(HttpStatusCode.OK, propia.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, otraVez.StatusCode);
    }

    [Fact]
    public async Task Profesor_ve_y_cancela_las_reservas_de_un_socio()
    {
        var socio = await _api.RegistrarAsync("gestor");
        var clase = await _api.CrearClaseAsync(DateTime.Now.AddDays(2));
        await _api.DarBonoAsync(socio.UsuarioId, 2);
        await socio.ReservarAsync(clase.Id);

        var reservas = await _api.Profesor.GetJsonAsync<List<ReservaResumenDto>>($"/api/reservas/usuario/{socio.UsuarioId}");
        var cancelar = await _api.Profesor.CancelarAsync(Assert.Single(reservas).Id);

        Assert.Equal(HttpStatusCode.OK, cancelar.StatusCode);
        Assert.Equal(EstadoReserva.Cancelada_A_Tiempo, (await UnicaReservaAsync(socio)).EstadoReserva);
        Assert.Equal(2, await SesionesAsync(socio));
    }
}
