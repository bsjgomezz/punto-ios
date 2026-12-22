using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Transferencias;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Locales;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>Configuración de la tienda: leer, guardar y quitar los datos para transferir, y qué formas de pago se ofrecen.</summary>
public class DatosParaTransferirHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Dueno = Guid.NewGuid();
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly CambiarDatosParaTransferirCommand Validos =
        new("punto.ios", "285 0590 9400 9041 8135 201", "Punto iOS SRL", "Macro", "20-12345678-6");

    private readonly PedidoRepoEnMemoria _pedidos = new() { Local = new Local(LocalId, "Punto iOS") };
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly PedidosOptions _opciones = new();

    private ObtenerDatosParaTransferirHandler Obtener() => new(_pedidos, new LocalFijo(LocalId));

    private CambiarDatosParaTransferirHandler Cambiar() =>
        new(_pedidos, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(Dueno), new RelojFijo(Ahora));

    private ObtenerOpcionesDePagoHandler Opciones() => new(_pedidos, new LocalFijo(LocalId), _opciones);

    [Fact]
    public async Task Guardar_normaliza_audita_y_las_opciones_ofrecen_transferencia()
    {
        var r = await Cambiar().HandleAsync(Validos, Ct);

        Assert.Equal(("2850590940090418135201", "20123456786"), (r.Valor!.Cbu, r.Valor.Cuit));
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal((EntidadesAuditadas.Local, AccionesAuditadas.Editado), (registro.Entidad, registro.Accion));
        Assert.Equal((LocalId, (Guid?)Dueno, Ahora), (registro.EntidadId, registro.UsuarioId, registro.Fecha));
        Assert.Equal(1, _pedidos.Guardados);
        Assert.Equal(new OpcionesDePagoDto(true, 12), (await Opciones().HandleAsync(Ct)).Valor);
        Assert.Equal(r.Valor, (await Obtener().HandleAsync(Ct)).Valor);
    }

    [Fact]
    public async Task Datos_invalidos_responden_los_campos_y_no_guardan()
    {
        var r = await Cambiar().HandleAsync(new("abc", "2850590940090418135202", "Punto iOS SRL", "Macro", "20123456780"), Ct);

        Assert.Equal((TipoError.Validacion, "datos_para_transferir_invalidos"), (r.Error!.Tipo, r.Error.Codigo));
        Assert.Equal(["alias", "cbu", "cuit"], (IEnumerable<string>)r.Error.Datos!["campos"]!);
        Assert.Null(_pedidos.Local!.DatosParaTransferir);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _pedidos.Guardados);
    }

    [Fact]
    public async Task Todo_vacio_quita_los_datos_y_las_opciones_ya_no_ofrecen_transferencia()
    {
        await Cambiar().HandleAsync(Validos, Ct);

        var r = await Cambiar().HandleAsync(new(null, "", "  ", null, ""), Ct);

        Assert.Equal(new DatosParaTransferirDto(null, null, null, null, null), r.Valor);
        Assert.Equal(r.Valor, (await Obtener().HandleAsync(Ct)).Valor);
        Assert.Equal(new OpcionesDePagoDto(false, 12), (await Opciones().HandleAsync(Ct)).Valor);
        Assert.Equal(2, _auditoria.Registros.Count);
    }

    [Fact]
    public async Task Guardar_lo_mismo_no_audita_ni_guarda_de_nuevo()
    {
        await Cambiar().HandleAsync(Validos, Ct);

        Assert.True((await Cambiar().HandleAsync(Validos, Ct)).EsExitoso);

        Assert.Single(_auditoria.Registros);
        Assert.Equal(1, _pedidos.Guardados);
    }

    [Fact]
    public async Task Las_horas_de_reserva_son_al_menos_una()
    {
        _opciones.HorasDeReserva = 0;

        Assert.Equal(new OpcionesDePagoDto(false, 1), (await Opciones().HandleAsync(Ct)).Valor);
    }
}
