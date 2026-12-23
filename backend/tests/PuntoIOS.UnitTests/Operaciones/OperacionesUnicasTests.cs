using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Operaciones;

/// <summary>Ids de operación en memoria (sin concurrencia: esa parte la prueban las de integración).</summary>
internal sealed class OperacionesEnMemoria : IOperacionesRepositorio
{
    public Dictionary<Guid, OperacionPrevia> Registradas { get; } = [];

    /// <summary>El caso de uso que reciben los handlers en las pruebas que no miran los ids.</summary>
    public static OperacionesUnicas Nuevas() => new(new OperacionesEnMemoria(), TimeProvider.System);

    public Task<OperacionPrevia?> ReservarAsync(
        Guid operacionId, string tipo, string huella, DateTimeOffset ahora, CancellationToken ct)
    {
        var previa = Registradas.GetValueOrDefault(operacionId);
        Registradas.TryAdd(operacionId, new OperacionPrevia(tipo, huella, Guid.Empty));
        return Task.FromResult(previa);
    }

    public Task CompletarAsync(Guid operacionId, Guid resultadoId, CancellationToken ct)
    {
        Registradas[operacionId] = Registradas[operacionId] with { ResultadoId = resultadoId };
        return Task.CompletedTask;
    }

    public Task SoltarAsync(Guid operacionId, CancellationToken ct)
    {
        Registradas.Remove(operacionId);
        return Task.CompletedTask;
    }
}

public class OperacionesUnicasTests
{
    private readonly OperacionesEnMemoria _guardadas = new();
    private readonly Guid _cuenta = Guid.NewGuid();
    private int _registros;

    private RegistrarGastoCommand Gasto(decimal monto = 100m, string? nota = null) => new(null, _cuenta, "Otros", monto, nota);

    private Task<Resultado<Guid>> EnviarAsync(Guid? operacionId, object contenido, string tipo = "gasto", bool falla = false) =>
        new OperacionesUnicas(_guardadas, new RelojFijo(DateTimeOffset.UnixEpoch)).EjecutarAsync(
            operacionId,
            tipo,
            contenido,
            id => id,
            (id, _) => Task.FromResult(Resultado<Guid>.Ok(id)),
            _ =>
            {
                _registros++;
                return Task.FromResult(
                    falla ? Resultado<Guid>.Falla(TipoError.Conflicto, "sin_stock", "No hay.") : Resultado<Guid>.Ok(Guid.NewGuid()));
            },
            default);

    [Fact]
    public async Task El_mismo_envio_devuelve_lo_registrado_y_otro_contenido_u_otra_operacion_se_rechazan()
    {
        var id = Guid.NewGuid();
        var original = await EnviarAsync(id, Gasto(100m));

        Assert.Equal(original.Valor, (await EnviarAsync(id, Gasto(100.00m))).Valor);
        Assert.Equal(OperacionesUnicas.Codigo, (await EnviarAsync(id, Gasto(100.01m))).Error!.Codigo);
        Assert.Equal(OperacionesUnicas.Codigo, (await EnviarAsync(id, Gasto(nota: "Otra"))).Error!.Codigo);
        Assert.Equal(OperacionesUnicas.Codigo, (await EnviarAsync(id, Gasto(100m), "retiro")).Error!.Codigo);
        Assert.Equal(1, _registros);
    }

    [Fact]
    public async Task Un_rechazo_deja_libre_el_id_para_mandarlo_corregido()
    {
        var id = Guid.NewGuid();
        Assert.Equal("sin_stock", (await EnviarAsync(id, Gasto(100m), falla: true)).Error!.Codigo);

        Assert.True((await EnviarAsync(id, Gasto(50m))).EsExitoso);
        Assert.Equal(2, _registros);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Sin_id_se_registra_siempre(string? id)
    {
        Guid? operacionId = id is null ? null : Guid.Parse(id);
        await EnviarAsync(operacionId, Gasto());
        await EnviarAsync(operacionId, Gasto());

        Assert.Equal(2, _registros);
        Assert.Empty(_guardadas.Registradas);
    }
}
