using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using PuntoIOS.Api.Plazos;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>Migraciones S23.4/S23.5: se sube desde la migración anterior, se verifica la columna y se baja.</summary>
public class MigracionPedidosWebYPlazoVencidoTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string AnteriorPedidosWeb = "20261130031355_GestionDeRoles";
    private const string PedidosWeb = "20261130144638_PedidosWebDeReparacion";
    private const string AvisoPlazoVencido = "20261130144711_AvisoPlazoVencido";

    [Fact]
    public async Task PedidosWebDeReparacion_agrega_solicitud_web_jsonb()
    {
        using var api = await TestApi.CrearAsync(postgres, SinMigrarAlArrancar());
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        var conexion = db.Database.GetConnectionString()!;

        await migrador.MigrateAsync(AnteriorPedidosWeb);
        Assert.False(await ColumnaExisteAsync(conexion, "solicitud_web"));

        await migrador.MigrateAsync(PedidosWeb);

        Assert.Equal("jsonb", await TipoDeColumnaAsync(conexion, "solicitud_web"));
        Assert.True(await ColumnaEsNullableAsync(conexion, "solicitud_web"));

        await migrador.MigrateAsync(AnteriorPedidosWeb);
        Assert.False(await ColumnaExisteAsync(conexion, "solicitud_web"));
    }

    [Fact]
    public async Task AvisoPlazoVencido_agrega_plazo_vencido_notificado_en()
    {
        using var api = await TestApi.CrearAsync(postgres, SinMigrarAlArrancar());
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        var conexion = db.Database.GetConnectionString()!;

        await migrador.MigrateAsync(PedidosWeb);
        Assert.False(await ColumnaExisteAsync(conexion, "plazo_vencido_notificado_en"));

        await migrador.MigrateAsync(AvisoPlazoVencido);

        Assert.Equal("timestamp with time zone", await TipoDeColumnaAsync(conexion, "plazo_vencido_notificado_en"));
        Assert.True(await ColumnaEsNullableAsync(conexion, "plazo_vencido_notificado_en"));

        await migrador.MigrateAsync(PedidosWeb);
        Assert.False(await ColumnaExisteAsync(conexion, "plazo_vencido_notificado_en"));
    }

    [Fact]
    public async Task El_vigilante_de_plazos_esta_desactivado_en_integracion()
    {
        using var api = await TestApi.CrearAsync(postgres);
        using var scope = api.Servicios.CreateScope();
        var opciones = scope.ServiceProvider.GetRequiredService<IOptions<PlazosDeRetiroOptions>>().Value;

        Assert.False(opciones.Habilitado);
        Assert.Equal(60, opciones.IntervaloMinutos);
    }

    private static Dictionary<string, string?> SinMigrarAlArrancar() =>
        new() { ["Database:MigrateOnStartup"] = "false" };

    private static async Task<bool> ColumnaExisteAsync(string conexion, string columna)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'ordenes_reparacion' AND column_name = @columna)",
            npgsql);
        comando.Parameters.AddWithValue("columna", columna);
        return (bool)(await comando.ExecuteScalarAsync())!;
    }

    private static Task<string> TipoDeColumnaAsync(string conexion, string columna) =>
        ConsultarAsync(conexion, "data_type", columna);

    private static async Task<bool> ColumnaEsNullableAsync(string conexion, string columna) =>
        await ConsultarAsync(conexion, "is_nullable", columna) == "YES";

    private static async Task<string> ConsultarAsync(string conexion, string campo, string columna)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {campo} FROM information_schema.columns WHERE table_name = 'ordenes_reparacion' AND column_name = @columna",
            npgsql);
        comando.Parameters.AddWithValue("columna", columna);
        return (string)(await comando.ExecuteScalarAsync())!;
    }
}
