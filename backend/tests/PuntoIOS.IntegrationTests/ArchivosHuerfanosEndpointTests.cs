using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.IntegrationTests;

/// <summary>Ayudas para comprobar que una subida que falla en la base no deja su archivo guardado.</summary>
internal static class AyudasArchivos
{
    /// <summary>Desde ahora la base rechaza esa acción de auditoría: la subida falla después de guardar el archivo.</summary>
    public static Task RomperAsync(TestApi api, string accion)
    {
        var sql = $"ALTER TABLE auditoria ADD CONSTRAINT prueba_{accion} CHECK (accion <> '{accion}') NOT VALID";
        return AyudasCompras.EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync(sql));
    }

    public static List<string> Guardados(TestApi api)
    {
        var carpeta = api.Servicios.GetRequiredService<IConfiguration>()["Archivos:Carpeta"]!;
        return Directory.Exists(carpeta) ? [.. Directory.EnumerateFiles(carpeta, "*", SearchOption.AllDirectories).Order()] : [];
    }

    /// <summary>La solicitud falla (500 o la excepción que deja pasar el servidor de pruebas) y no queda ningún archivo nuevo.</summary>
    public static async Task FallaSinDejarArchivosAsync(TestApi api, Func<Task<HttpResponseMessage>> subir)
    {
        var antes = Guardados(api);
        var fallo = false;
        try
        {
            fallo = (int)(await subir()).StatusCode >= 500;
        }
        catch (Exception ex) when (ex is DbUpdateException or HttpRequestException)
        {
            fallo = true;
        }

        Assert.True(fallo, "La subida tenía que fallar en la base.");
        Assert.Equal(antes, Guardados(api));
    }
}

/// <summary>Si la base falla después de guardar una foto, el archivo se borra (no queda ocupando lugar sin dueño).</summary>
public class ArchivosHuerfanosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    private static MultipartFormDataContent Foto(string campo = "foto")
    {
        var archivo = new ByteArrayContent(Png);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return new MultipartFormDataContent { { archivo, campo, "foto.png" } };
    }

    [Fact]
    public async Task Las_fotos_de_ordenes_celulares_y_accesorios_no_quedan_sueltas()
    {
        using var api = await TestApi.CrearAsync(postgres, CompraDeIphonesEndpointTests.LimitesAltos);
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        var celular = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var (producto, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda");
        string[] rutas =
        [
            $"{AyudasOrdenes.Ruta}/{orden.Id}/fotos",
            $"{AyudasFinanzas.RutaCelulares}/{celular}/fotos",
            $"{AyudasCompras.RutaAccesorios}/{producto}/fotos",
        ];
        foreach (var ruta in rutas)
        {
            var cantidad = AyudasArchivos.Guardados(api).Count;
            Assert.True((await admin.PostAsync(ruta, Foto())).IsSuccessStatusCode, ruta);
            Assert.Equal(cantidad + 1, AyudasArchivos.Guardados(api).Count);
        }

        await AyudasArchivos.RomperAsync(api, AccionesAuditadas.FotoAgregada);

        foreach (var ruta in rutas)
        {
            await AyudasArchivos.FallaSinDejarArchivosAsync(api, () => admin.PostAsync(ruta, Foto()));
        }
    }

    [Fact]
    public async Task La_foto_de_perfil_que_falla_se_borra_y_la_anterior_queda()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var cliente = api.Cliente(TestApi.CrearToken("uid-ana", "ana@x.com"));
        Assert.True((await cliente.GetAsync("/api/v1/sesion")).IsSuccessStatusCode);
        Assert.True((await cliente.PutAsync("/api/v1/mi-cuenta/foto", Foto("archivo"))).IsSuccessStatusCode);
        Assert.Single(AyudasArchivos.Guardados(api));
        await AyudasArchivos.RomperAsync(api, AccionesAuditadas.FotoCambiada);

        await AyudasArchivos.FallaSinDejarArchivosAsync(api, () => cliente.PutAsync("/api/v1/mi-cuenta/foto", Foto("archivo")));

        Assert.True((await cliente.GetAsync("/api/v1/mi-cuenta/foto")).IsSuccessStatusCode);
    }
}
