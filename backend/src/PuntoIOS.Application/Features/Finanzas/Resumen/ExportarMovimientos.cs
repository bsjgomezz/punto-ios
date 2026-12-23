using System.Globalization;
using System.Text;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Resumen;

/// <summary>Archivo CSV listo para descargar.</summary>
public sealed record ArchivoCsv(byte[] Contenido, string NombreDeArchivo)
{
    public const string TipoContenido = "text/csv; charset=utf-8";
}

/// <summary>
/// CSV del libro de movimientos para Excel en español de Argentina (S34): UTF-8 con BOM, separador <c>;</c>, coma
/// decimal sin separador de miles, fechas <c>dd/MM/yyyy HH:mm</c> en hora de Argentina y fin de línea CRLF. Columnas
/// <c>Fecha;Cuenta;Tipo;Origen;Categoría;Descripción;Entró;Salió</c>, con las palabras de las pantallas y nunca con los
/// códigos del libro: Tipo es "Entró" o "Salió" según el efecto sobre la cuenta, y el monto va en la columna de ese nombre;
/// Origen, con <see cref="NombreDeOrigen"/>; cuenta y categoría ya se guardan con su nombre. Un campo con <c>;</c>, comillas o saltos de línea va
/// entre comillas (las comillas internas se duplican); un texto que empieza con <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>,
/// tabulación o retorno lleva un apóstrofo adelante para que Excel no lo tome como fórmula.
/// </summary>
public static class CsvDeMovimientos
{
    public const string Encabezado = "Fecha;Cuenta;Tipo;Origen;Categoría;Descripción;Entró;Salió";

    /// <summary>Los mismos nombres que muestra el panel (frontend, <c>nombreDeOrigen</c> de features/finanzas/api.ts).</summary>
    private static readonly Dictionary<string, string> NombresDeOrigen = new()
    {
        [OrigenesDeMovimientoDeDinero.Reparacion] = "Reparación",
        [OrigenesDeMovimientoDeDinero.Sena] = "Seña",
        [OrigenesDeMovimientoDeDinero.VentaCelular] = "Venta de celular",
        [OrigenesDeMovimientoDeDinero.Mostrador] = "Mostrador",
        [OrigenesDeMovimientoDeDinero.PedidoWeb] = "Pedido web",
        [OrigenesDeMovimientoDeDinero.Compra] = "Compra",
        [OrigenesDeMovimientoDeDinero.Gasto] = "Gasto",
        [OrigenesDeMovimientoDeDinero.Retiro] = "Retiro",
        [OrigenesDeMovimientoDeDinero.Transferencia] = "Transferencia",
        [OrigenesDeMovimientoDeDinero.Cierre] = "Al contar la plata",
        [OrigenesDeMovimientoDeDinero.EfectivoInicial] = "Efectivo inicial",
        [OrigenesDeMovimientoDeDinero.CompraCelular] = "Compra de celular",
        [OrigenesDeMovimientoDeDinero.ArregloCelular] = "Arreglo de celular",
    };

    private static readonly UTF8Encoding Utf8ConBom = new(encoderShouldEmitUTF8Identifier: true);

    /// <param name="hayOcultos">Agrega un último renglón que avisa que hay movimientos que no se ven, sin monto ni cantidad.</param>
    public static byte[] Generar(
        IEnumerable<MovimientoDeDinero> movimientos, IReadOnlyDictionary<Guid, string> nombresDeCuentas, bool hayOcultos = false)
    {
        var texto = new StringBuilder();
        texto.Append(Encabezado).Append("\r\n");
        foreach (var m in movimientos)
        {
            var efecto = m.EfectoSobreSaldo;
            texto
                .Append(m.Fecha.ToOffset(ListarMovimientosDeDineroHandler.HusoHorario).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)).Append(';')
                .Append(Campo(nombresDeCuentas.GetValueOrDefault(m.CuentaId, string.Empty))).Append(';')
                .Append(Campo(efecto > 0 ? "Entró" : "Salió")).Append(';')
                .Append(Campo(NombreDeOrigen(m.Origen))).Append(';')
                .Append(Campo(m.Categoria)).Append(';')
                .Append(Campo(m.Descripcion)).Append(';')
                .Append(efecto > 0 ? Monto(efecto) : string.Empty).Append(';')
                .Append(efecto < 0 ? Monto(-efecto) : string.Empty)
                .Append("\r\n");
        }

        if (hayOcultos)
        {
            texto.Append(";;;;;").Append(MovimientosOcultos.Aviso).Append(";;\r\n");
        }

        var preambulo = Utf8ConBom.GetPreamble();
        var cuerpo = Utf8ConBom.GetBytes(texto.ToString());
        return [.. preambulo, .. cuerpo];
    }

    /// <summary>Nombre del origen para la gente; uno desconocido va tal cual, como en el panel.</summary>
    public static string NombreDeOrigen(string origen) => NombresDeOrigen.GetValueOrDefault(origen, origen);

    /// <summary>
    /// "Punto iOS - plata del 01-12-2026 al 23-12-2026.csv"; con un solo día, "Punto iOS - plata del 23-12-2026.csv". El
    /// frontend arma el mismo si no puede leer el del servidor.
    /// </summary>
    public static string NombreDeArchivo(DateOnly desde, DateOnly hasta)
    {
        var dias = desde == hasta
            ? string.Create(CultureInfo.InvariantCulture, $"{desde:dd-MM-yyyy}")
            : string.Create(CultureInfo.InvariantCulture, $"{desde:dd-MM-yyyy} al {hasta:dd-MM-yyyy}");
        return $"Punto iOS - plata del {dias}.csv";
    }

    /// <summary>"1234,50": dos decimales con coma, sin separador de miles.</summary>
    public static string Monto(decimal monto) =>
        monto.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>Texto escapado para el CSV (ver la descripción de la clase).</summary>
    public static string Campo(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return string.Empty;
        }

        if (valor[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            valor = "'" + valor;
        }

        return valor.IndexOfAny([';', '"', '\r', '\n']) >= 0
            ? "\"" + valor.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : valor;
    }
}

/// <param name="CuentaId">Opcional: solo los movimientos de esa cuenta.</param>
public sealed record ExportarMovimientosQuery(DateOnly? Desde, DateOnly? Hasta, Guid? CuentaId);

/// <summary>
/// Exporta el libro de movimientos del período a CSV (<c>GET /finanzas/movimientos/exportar</c>, <c>finanzas.ver</c>),
/// del más viejo al más nuevo; nombre, <see cref="CsvDeMovimientos.NombreDeArchivo"/>. Mismas validaciones de rango que el
/// resumen. Una cuenta inexistente o de otro local da el archivo solo con el encabezado.
/// </summary>
public sealed class ExportarMovimientosHandler(
    IResumenFinancieroRepositorio resumen, IFinanzasRepositorio finanzas, ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<ArchivoCsv>> HandleAsync(ExportarMovimientosQuery consulta, CancellationToken ct)
    {
        if (RangoDelReporte.Validar(consulta.Desde, consulta.Hasta) is { } error)
        {
            return Resultado<ArchivoCsv>.Falla(error);
        }

        var desde = consulta.Desde!.Value;
        var hasta = consulta.Hasta!.Value;
        var (inicio, fin) = RangoDelReporte.Instantes(desde, hasta);
        var ocultos = MovimientosOcultos.Para(usuarioActual);
        var todos = await resumen.ListarMovimientosAsync(inicio, fin, consulta.CuentaId, ct);
        var movimientos = todos.Where(m => !ocultos.Contains(m.Origen)).ToList();
        var cuentas = (await finanzas.ListarCuentasAsync(ct)).ToDictionary(c => c.Id, c => c.Nombre);
        return Resultado<ArchivoCsv>.Ok(new ArchivoCsv(
            CsvDeMovimientos.Generar(movimientos, cuentas, hayOcultos: movimientos.Count < todos.Count),
            CsvDeMovimientos.NombreDeArchivo(desde, hasta)));
    }
}
