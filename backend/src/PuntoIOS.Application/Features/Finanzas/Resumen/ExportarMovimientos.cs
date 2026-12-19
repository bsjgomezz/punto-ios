using System.Globalization;
using System.Text;
using PuntoIOS.Application.Common.Results;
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
/// <c>Fecha;Cuenta;Tipo;Origen;Categoría;Descripción;Ingreso;Egreso</c>: Tipo y Origen van con su código del libro; el
/// monto va en Ingreso o en Egreso según su efecto sobre la cuenta. Un campo con <c>;</c>, comillas o saltos de línea va
/// entre comillas (las comillas internas se duplican); un texto que empieza con <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>,
/// tabulación o retorno lleva un apóstrofo adelante para que Excel no lo tome como fórmula.
/// </summary>
public static class CsvDeMovimientos
{
    public const string Encabezado = "Fecha;Cuenta;Tipo;Origen;Categoría;Descripción;Ingreso;Egreso";

    private static readonly UTF8Encoding Utf8ConBom = new(encoderShouldEmitUTF8Identifier: true);

    public static byte[] Generar(IEnumerable<MovimientoDeDinero> movimientos, IReadOnlyDictionary<Guid, string> nombresDeCuentas)
    {
        var texto = new StringBuilder();
        texto.Append(Encabezado).Append("\r\n");
        foreach (var m in movimientos)
        {
            var efecto = m.EfectoSobreSaldo;
            texto
                .Append(m.Fecha.ToOffset(ListarMovimientosDeDineroHandler.HusoHorario).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)).Append(';')
                .Append(Campo(nombresDeCuentas.GetValueOrDefault(m.CuentaId, string.Empty))).Append(';')
                .Append(Campo(m.Tipo)).Append(';')
                .Append(Campo(m.Origen)).Append(';')
                .Append(Campo(m.Categoria)).Append(';')
                .Append(Campo(m.Descripcion)).Append(';')
                .Append(efecto > 0 ? Monto(efecto) : string.Empty).Append(';')
                .Append(efecto < 0 ? Monto(-efecto) : string.Empty)
                .Append("\r\n");
        }

        var preambulo = Utf8ConBom.GetPreamble();
        var cuerpo = Utf8ConBom.GetBytes(texto.ToString());
        return [.. preambulo, .. cuerpo];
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
/// del más viejo al más nuevo; nombre <c>movimientos-AAAA-MM-DD_AAAA-MM-DD.csv</c>. Mismas validaciones de rango que el
/// resumen. Una cuenta inexistente o de otro local da el archivo solo con el encabezado.
/// </summary>
public sealed class ExportarMovimientosHandler(IResumenFinancieroRepositorio resumen, IFinanzasRepositorio finanzas)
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
        var movimientos = await resumen.ListarMovimientosAsync(inicio, fin, consulta.CuentaId, ct);
        var cuentas = (await finanzas.ListarCuentasAsync(ct)).ToDictionary(c => c.Id, c => c.Nombre);
        var nombre = string.Create(
            CultureInfo.InvariantCulture, $"movimientos-{desde:yyyy-MM-dd}_{hasta:yyyy-MM-dd}.csv");
        return Resultado<ArchivoCsv>.Ok(new ArchivoCsv(CsvDeMovimientos.Generar(movimientos, cuentas), nombre));
    }
}
