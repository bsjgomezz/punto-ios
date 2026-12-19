using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Caja;

/// <param name="Ingresos">Ingresos en efectivo hechos con la caja abierta (sin el ajuste del cierre).</param>
/// <param name="Egresos">Egresos en efectivo hechos con la caja abierta (sin el ajuste del cierre).</param>
/// <param name="Esperado">Inicial + ingresos − egresos: en vivo si está abierta; el fijado al cerrar si está cerrada.</param>
/// <param name="Diferencia">Contado − esperado (positivo sobrante, negativo faltante); null si está abierta.</param>
public sealed record CajaDiariaDto(
    Guid Id,
    string Estado,
    Guid CuentaId,
    DateTimeOffset AbiertaEn,
    Guid? AbiertaPorUsuarioId,
    decimal EfectivoInicial,
    decimal Ingresos,
    decimal Egresos,
    decimal Esperado,
    DateTimeOffset? CerradaEn,
    Guid? CerradaPorUsuarioId,
    decimal? EfectivoContado,
    decimal? Diferencia,
    string? NotaCierre)
{
    public static CajaDiariaDto Desde(CajaDiaria caja, TotalesDeCaja totales) => new(
        caja.Id,
        caja.Estado,
        caja.CuentaId,
        caja.AbiertaEn,
        caja.AbiertaPorUsuarioId,
        caja.EfectivoInicial,
        totales.Ingresos,
        totales.Egresos,
        caja.Esperado ?? CajaDiaria.CalcularEsperado(caja.EfectivoInicial, totales.Ingresos, totales.Egresos),
        caja.CerradaEn,
        caja.CerradaPorUsuarioId,
        caja.EfectivoContado,
        caja.Diferencia,
        caja.NotaCierre);
}

/// <param name="Abierta">Si hay una caja abierta en el local (si no, el panel avisa "Abrí la caja").</param>
/// <param name="Caja">La caja abierta con sus totales en vivo, o null.</param>
/// <param name="Movimientos">Movimientos de la caja abierta, el más nuevo primero (hasta 200).</param>
/// <param name="CantidadDeMovimientos">Cuántos movimientos tiene la caja abierta en total.</param>
/// <param name="SugerenciaEfectivoInicial">Lo contado en el último cierre (para abrir la próxima), o null si nunca se cerró.</param>
public sealed record CajaActualDto(
    bool Abierta,
    CajaDiariaDto? Caja,
    IReadOnlyList<MovimientoDeDineroDto> Movimientos,
    int CantidadDeMovimientos,
    decimal? SugerenciaEfectivoInicial);

public sealed record AbrirCajaCommand(decimal? EfectivoInicial);

/// <param name="CajaId">Opcional: la caja que se quiere cerrar (la que el usuario está viendo). Si se informa y ya no es la abierta, 409.</param>
public sealed record CerrarCajaCommand(Guid? CajaId, decimal? EfectivoContado, string? Nota);

public static class CajaErrores
{
    public static Error Invalido(string codigo, string mensaje) => new(TipoError.Validacion, codigo, mensaje);

    public static Error YaAbierta() => new(TipoError.Conflicto, "caja_ya_abierta", "Ya hay una caja abierta en el local.");

    public static Error NoAbierta() => new(TipoError.Conflicto, "caja_no_abierta", "No hay una caja abierta para cerrar.");

    public static Error YaCerrada() => new(TipoError.Conflicto, "caja_ya_cerrada", "Esa caja ya está cerrada.");

    public static Error SinCuentaEfectivo() => new(
        TipoError.Conflicto, "cuenta_efectivo_inexistente", "El local no tiene una cuenta de efectivo activa para la caja.");

    public static Error EfectivoInvalido(string codigo) => Invalido(
        codigo, "El efectivo es obligatorio, no puede ser negativo, admite hasta 2 decimales y no puede superar 99.999.999,99.");
}

/// <summary>
/// La caja del día (<c>GET /finanzas/caja</c>): si hay una abierta, sus totales en vivo (ingresos y egresos en efectivo
/// asociados, esperado = inicial + ingresos − egresos) y sus movimientos; siempre, la sugerencia de efectivo inicial
/// (lo contado en el último cierre).
/// </summary>
public sealed class ObtenerCajaActualHandler(ICajaRepositorio cajas, IFinanzasRepositorio finanzas)
{
    public const int MaximoDeMovimientos = 200;

    public async Task<CajaActualDto> HandleAsync(CancellationToken ct)
    {
        var sugerencia = (await cajas.ObtenerUltimaCerradaAsync(ct))?.EfectivoContado;
        var caja = await cajas.ObtenerAbiertaAsync(ct);
        if (caja is null)
        {
            return new CajaActualDto(false, null, [], 0, sugerencia);
        }

        var totales = await cajas.TotalesAsync(caja.Id, ct);
        var (movimientos, total) = await cajas.MovimientosAsync(caja.Id, MaximoDeMovimientos, ct);
        var cuentas = (await finanzas.ListarCuentasAsync(ct)).ToDictionary(c => c.Id, c => c.Nombre);
        return new CajaActualDto(
            true,
            CajaDiariaDto.Desde(caja, totales),
            movimientos.Select(m => MovimientoDeDineroDto.Desde(m, cuentas)).ToList(),
            total,
            sugerencia);
    }
}

/// <summary>
/// Abre la caja del día sobre la cuenta de efectivo del local (<c>POST /finanzas/caja/abrir</c>). Efectivo inicial
/// obligatorio, de 0 a 99.999.999,99 con 2 decimales (400 <c>efectivo_inicial_invalido</c>). Una sola abierta por local:
/// 409 <c>caja_ya_abierta</c>, también si otra apertura simultánea ganó (índice único parcial de la base). Sin cuenta de
/// efectivo activa: 409 <c>cuenta_efectivo_inexistente</c>.
/// </summary>
public sealed class AbrirCajaHandler(
    ICajaRepositorio cajas,
    IFinanzasRepositorio finanzas,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<CajaDiariaDto>> HandleAsync(AbrirCajaCommand comando, CancellationToken ct)
    {
        if (comando.EfectivoInicial is not { } inicial || !CajaDiaria.MontoEsValido(inicial))
        {
            return Resultado<CajaDiariaDto>.Falla(CajaErrores.EfectivoInvalido("efectivo_inicial_invalido"));
        }

        if (await cajas.ObtenerAbiertaAsync(ct) is not null)
        {
            return Resultado<CajaDiariaDto>.Falla(CajaErrores.YaAbierta());
        }

        var efectivo = await finanzas.ObtenerCuentaEfectivoAsync(ct);
        if (efectivo is null)
        {
            return Resultado<CajaDiariaDto>.Falla(CajaErrores.SinCuentaEfectivo());
        }

        var caja = CajaDiaria.Abrir(
            local.LocalId, efectivo.Id, inicial, usuarioActual.GetCurrentUser()?.UsuarioId, reloj.GetUtcNow());
        if (!await cajas.IntentarAbrirAsync(caja, ct))
        {
            return Resultado<CajaDiariaDto>.Falla(CajaErrores.YaAbierta());
        }

        return Resultado<CajaDiariaDto>.Ok(CajaDiariaDto.Desde(caja, TotalesDeCaja.Cero));
    }
}

/// <summary>
/// Cierra la caja abierta (<c>POST /finanzas/caja/cerrar</c>) en una transacción con la fila de la caja bloqueada
/// (<c>FOR UPDATE</c>; los cobros en efectivo en curso la tienen <c>FOR SHARE</c>, así que el cierre los espera y los
/// cuenta). Esperado = inicial + ingresos − egresos en efectivo de esa caja; diferencia = contado − esperado. Si la
/// diferencia no es cero, la nota es obligatoria (3 a 300; 400 <c>nota_obligatoria</c> / <c>nota_invalida</c>) y se
/// registra el ajuste en la cuenta de efectivo, categoría "Ajuste de caja", origen <c>cierre</c> (id = la caja): un
/// sobrante es un INGRESO y un faltante un EGRESO, por el valor absoluto de la diferencia. Errores: 400
/// <c>efectivo_contado_invalido</c>; 409 <c>caja_no_abierta</c> (no hay caja abierta) o <c>caja_ya_cerrada</c> (la
/// <c>cajaId</c> indicada ya no es la abierta). Una caja cerrada no se reabre.
/// </summary>
public sealed class CerrarCajaHandler(
    ICajaRepositorio cajas,
    IFinanzasRepositorio finanzas,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<CajaDiariaDto>> HandleAsync(CerrarCajaCommand comando, CancellationToken ct)
    {
        if (comando.EfectivoContado is not { } contado || !CajaDiaria.MontoEsValido(contado))
        {
            return Resultado<CajaDiariaDto>.Falla(CajaErrores.EfectivoInvalido("efectivo_contado_invalido"));
        }

        if (!CajaDiaria.NotaEsValida(comando.Nota))
        {
            return Resultado<CajaDiariaDto>.Falla(CajaErrores.Invalido(
                "nota_invalida",
                $"La nota tiene que tener entre {CajaDiaria.LargoMinimoNota} y {CajaDiaria.LargoMaximoNota} caracteres."));
        }

        return await finanzas.EjecutarEnTransaccionAsync(token => CerrarAsync(comando, contado, token), ct);
    }

    private async Task<Resultado<CajaDiariaDto>> CerrarAsync(CerrarCajaCommand comando, decimal contado, CancellationToken ct)
    {
        await cajas.BloquearAbiertaAsync(ct);
        var caja = await cajas.ObtenerAbiertaAsync(ct);
        if (caja is null)
        {
            return Resultado<CajaDiariaDto>.Falla(comando.CajaId is null ? CajaErrores.NoAbierta() : CajaErrores.YaCerrada());
        }

        if (comando.CajaId is { } cajaId && cajaId != Guid.Empty && cajaId != caja.Id)
        {
            return Resultado<CajaDiariaDto>.Falla(CajaErrores.YaCerrada());
        }

        var totales = await cajas.TotalesAsync(caja.Id, ct);
        var esperado = CajaDiaria.CalcularEsperado(caja.EfectivoInicial, totales.Ingresos, totales.Egresos);
        if (contado != esperado && string.IsNullOrWhiteSpace(comando.Nota))
        {
            return Resultado<CajaDiariaDto>.Falla(new Error(
                TipoError.Validacion,
                "nota_obligatoria",
                "Hay diferencia entre lo contado y lo esperado: escribí una nota.",
                new Dictionary<string, object?> { ["esperado"] = esperado, ["diferencia"] = contado - esperado }));
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var ajuste = caja.Cerrar(contado, totales.Ingresos, totales.Egresos, comando.Nota, usuarioId, ahora);
        if (ajuste is not null)
        {
            finanzas.AgregarMovimiento(MovimientoDeDinero.Crear(
                local.LocalId,
                caja.CuentaId,
                ahora,
                ajuste.Tipo,
                CategoriasDeMovimientoDeDinero.AjusteDeCaja,
                ajuste.Monto,
                OrigenesDeMovimientoDeDinero.Cierre,
                caja.Id,
                caja.NotaCierre,
                usuarioId,
                ahora,
                caja.Id));
        }

        await finanzas.GuardarCambiosAsync(ct);
        return Resultado<CajaDiariaDto>.Ok(CajaDiariaDto.Desde(caja, totales));
    }
}

/// <summary>Historial de cajas del local (<c>GET /finanzas/caja/historial</c>), paginado, la más nueva primero.</summary>
public sealed class ListarCajasHandler(ICajaRepositorio cajas)
{
    public async Task<PagedResult<CajaDiariaDto>> HandleAsync(PageRequest pagina, CancellationToken ct)
    {
        var pagCajas = await cajas.ListarAsync(pagina, ct);
        var totales = await cajas.TotalesPorCajaAsync(pagCajas.Items.Select(c => c.Id).ToList(), ct);
        return new PagedResult<CajaDiariaDto>(
            pagCajas.Items.Select(c => CajaDiariaDto.Desde(c, totales.GetValueOrDefault(c.Id, TotalesDeCaja.Cero))).ToList(),
            pagCajas.Page,
            pagCajas.PageSize,
            pagCajas.TotalCount);
    }
}
