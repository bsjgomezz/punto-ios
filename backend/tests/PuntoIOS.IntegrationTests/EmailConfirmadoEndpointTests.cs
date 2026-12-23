using System.Net;
using System.Net.Http.Json;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Domain.Celulares;
using static PuntoIOS.IntegrationTests.CompraDeIphonesEndpointTests;

namespace PuntoIOS.IntegrationTests;

/// <summary>Un iPhone se aparta solo con el email confirmado, y vale lo que dice el token con el que se pide.</summary>
public class EmailConfirmadoEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Sin_confirmar_el_email_no_se_aparta_un_iphone_y_los_accesorios_si_se_piden()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var iphone = await PublicarIphoneAsync(admin);
        var funda = await PublicarFundaAsync(admin);

        // La cuenta ya figura confirmada en la base (CompradorAsync entra con el email verificado): no alcanza.
        await CompradorAsync(api, "uid-ana", iphone);
        var sinConfirmar = api.Cliente(TestApi.CrearToken("uid-ana", "uid-ana@x.com", emailVerificado: false));
        await PonerEnElCarritoAsync(sinConfirmar, [funda], iphone);

        await ProblemaAsync(await PedirAsync(sinConfirmar, 875_000m, [iphone]), HttpStatusCode.Forbidden, "email_sin_confirmar");

        Assert.Equal((EstadosDeCelular.Disponible, (Guid?)null), await CelularEnLaBaseAsync(api, iphone));
        Assert.Equal(0, await StockReservadoAsync(api, funda));
        var carrito = (await sinConfirmar.GetFromJsonAsync<Application.Features.Pedidos.CarritoDto>("/api/v1/mi-cuenta/carrito"))!;
        Assert.Equal((1, 1, 875_000m), (carrito.Items.Count, carrito.Celulares.Count, carrito.Total));

        // Solo accesorios: como siempre.
        await PonerEnElCarritoAsync(sinConfirmar, [funda]);
        await PedidoAsync(await PedirAsync(sinConfirmar, 25_000m, []));

        // Con el token renovado, el mismo carrito pasa.
        var confirmada = api.Cliente(TestApi.CrearToken("uid-ana", "uid-ana@x.com"));
        await PonerEnElCarritoAsync(confirmada, [], iphone);
        await PedidoAsync(await PedirAsync(confirmada, 850_000m, [iphone]));
    }
}
