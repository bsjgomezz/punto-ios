using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Dispositivos;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Ayudas para llevar órdenes por el flujo simplificado (SDD §6) con los endpoints de acción, como lo haría el taller.
/// </summary>
internal static class AyudasOrdenes
{
    public const string Ruta = "/api/v1/reparaciones";

    public const string InformeValido = "La placa tiene un corto en la línea principal y no tiene arreglo.";

    /// <summary>Cliente, equipo y orden nueva (nace "recibido").</summary>
    public static async Task<OrdenReparacionDto> OrdenAsync(
        HttpClient admin, string? desbloqueoTipo = null, string? desbloqueoValor = null)
    {
        var (clienteId, equipoId) = await ClienteYEquipoAsync(admin);
        var creada = await admin.PostAsJsonAsync(
            Ruta,
            new RecibirEquipoRequest(clienteId, equipoId, null, "No carga", ["conector_carga"], null, null, null, desbloqueoTipo, desbloqueoValor));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        return (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
    }

    /// <summary>
    /// Orden "a la espera de recibir", como la dejaría el formulario web (S23.4, todavía sin endpoint): se guarda directo
    /// en la base, con el cliente y el equipo creados por la API.
    /// </summary>
    public static async Task<Guid> PedidoWebAsync(TestApi api, HttpClient admin)
    {
        var (clienteId, equipoId) = await ClienteYEquipoAsync(admin);
        var pedido = OrdenReparacion.PendienteDeRecepcion(
            LocalesDeSistema.PrincipalId, clienteId, equipoId, "No enciende", DateTimeOffset.UtcNow);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        db.OrdenesReparacion.Add(pedido);
        await db.SaveChangesAsync();
        return pedido.Id;
    }

    private static async Task<(Guid ClienteId, Guid EquipoId)> ClienteYEquipoAsync(HttpClient admin)
    {
        var cliente = (await (await admin.PostAsJsonAsync(
                "/api/v1/clientes",
                new CrearClienteRequest("Ana", "Pérez", "3498 111111", null, null, null, PermitirDuplicado: true)))
            .Content.ReadFromJsonAsync<ClienteDto>())!;
        var equipo = (await (await admin.PostAsJsonAsync(
                $"/api/v1/clientes/{cliente.Id}/dispositivos", new CrearDispositivoRequest("Apple", "iPhone 13", null, null, null, null)))
            .Content.ReadFromJsonAsync<DispositivoDto>())!;
        return (cliente.Id, equipo.Id);
    }

    public static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    public static async Task<OrdenReparacionDto> OrdenDeAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
    }

    public static Task<HttpResponseMessage> RecibirAsync(HttpClient cliente, Guid ordenId) =>
        cliente.PostAsync($"{Ruta}/{ordenId}/recibir", null);

    public static Task<HttpResponseMessage> IniciarDiagnosticoAsync(HttpClient cliente, Guid ordenId) =>
        cliente.PostAsync($"{Ruta}/{ordenId}/diagnostico/iniciar", null);

    public static Task<HttpResponseMessage> NoRealizarAsync(HttpClient cliente, Guid ordenId, string? informe = InformeValido) =>
        cliente.PostAsJsonAsync($"{Ruta}/{ordenId}/no-realizar", new NoRealizarRequest(informe));

    public static Task<HttpResponseMessage> TerminarAsync(HttpClient cliente, Guid ordenId, bool confirmaTesteo = true) =>
        cliente.PostAsJsonAsync($"{Ruta}/{ordenId}/terminar", new TerminarRequest(confirmaTesteo));

    public static Task<HttpResponseMessage> CancelarAsync(HttpClient cliente, Guid ordenId) =>
        cliente.PostAsync($"{Ruta}/{ordenId}/cancelar", null);

    /// <summary>Versión nueva con un repuesto: borrador (<paramref name="enviar"/> false) o "Guardar y enviar".</summary>
    public static async Task<HttpResponseMessage> PresupuestarAsync(
        HttpClient cliente, Guid ordenId, bool enviar = true, decimal monto = 8000m) =>
        await cliente.PostAsJsonAsync(
            $"{Ruta}/{ordenId}/presupuestos",
            new CrearVersionPresupuestoRequest([await AyudasProveedores.RepuestoAsync(cliente, "Conector de carga", monto)], enviar));

    public static Task<HttpResponseMessage> EnviarPresupuestoAsync(HttpClient cliente, Guid ordenId) =>
        cliente.PostAsync($"{Ruta}/{ordenId}/presupuestos/vigente/enviar", null);

    public static Task<HttpResponseMessage> ResponderAsync(HttpClient cliente, Guid ordenId, bool aprobado) =>
        cliente.PostAsJsonAsync($"{Ruta}/{ordenId}/presupuestos/respuesta", new ResponderPresupuestoRequest(aprobado));

    public static Task<HttpResponseMessage> EntregarAsync(
        HttpClient cliente, Guid ordenId, string? garantiaCodigo = "sin_garantia", decimal? montoCobrado = 0m,
        string? metodoPago = "efectivo") =>
        cliente.PostAsJsonAsync($"{Ruta}/{ordenId}/entrega", new EntregarOrdenRequest(garantiaCodigo, montoCobrado, metodoPago));

    /// <summary>
    /// Lleva una orden "recibido" hasta <paramref name="estado"/> con los endpoints de acción (con un cliente que tenga
    /// todos los permisos, p. ej. el administrador). Cada paso tiene que responder 200.
    /// </summary>
    public static async Task LlevarAsync(HttpClient admin, Guid ordenId, string estado)
    {
        Func<Task<HttpResponseMessage>>[] pasos = estado switch
        {
            EstadosDeReparacion.Recibido => [],
            EstadosDeReparacion.Diagnosticando => [() => IniciarDiagnosticoAsync(admin, ordenId)],
            EstadosDeReparacion.EsperandoAprobacion =>
                [() => IniciarDiagnosticoAsync(admin, ordenId), () => PresupuestarAsync(admin, ordenId)],
            EstadosDeReparacion.Aprobado =>
            [
                () => IniciarDiagnosticoAsync(admin, ordenId), () => PresupuestarAsync(admin, ordenId),
                () => ResponderAsync(admin, ordenId, true),
            ],
            EstadosDeReparacion.ListoParaRetirar =>
            [
                () => IniciarDiagnosticoAsync(admin, ordenId), () => PresupuestarAsync(admin, ordenId),
                () => ResponderAsync(admin, ordenId, true), () => TerminarAsync(admin, ordenId),
            ],
            EstadosDeReparacion.DevolucionSinReparar =>
                [() => IniciarDiagnosticoAsync(admin, ordenId), () => NoRealizarAsync(admin, ordenId)],
            EstadosDeReparacion.Entregado =>
            [
                () => IniciarDiagnosticoAsync(admin, ordenId), () => PresupuestarAsync(admin, ordenId),
                () => ResponderAsync(admin, ordenId, true), () => TerminarAsync(admin, ordenId),
                () => EntregarAsync(admin, ordenId, "30_dias", 8000m, "efectivo"),
            ],
            EstadosDeReparacion.Cancelado => [() => CancelarAsync(admin, ordenId)],
            _ => throw new ArgumentException($"No hay camino de prueba hasta \"{estado}\".", nameof(estado)),
        };

        foreach (var paso in pasos)
        {
            var respuesta = await paso();
            Assert.True(
                respuesta.StatusCode == HttpStatusCode.OK,
                $"Llevando la orden a {estado}: {respuesta.StatusCode} {await respuesta.Content.ReadAsStringAsync()}");
        }

        Assert.Equal(estado, (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{ordenId}"))!.Estado);
    }
}
