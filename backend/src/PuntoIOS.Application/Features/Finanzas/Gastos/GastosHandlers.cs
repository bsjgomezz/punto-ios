using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Operaciones;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Finanzas.Gastos;

/// <summary>
/// Un gasto operativo o un retiro personal (S32). No hay tabla propia: es el EGRESO del libro con origen <c>gasto</c> o
/// <c>retiro</c> (su id es el id del origen); la anulación es el INGRESO contrario con el mismo origen e id, cuya
/// descripción es el motivo. Nada se borra.
/// </summary>
/// <param name="Fecha">Momento del gasto: el de la carga si es de hoy; las 12:00 de Argentina del día indicado si es anterior.</param>
/// <param name="Nota">La nota del gasto (descripción del egreso).</param>
public sealed record EgresoManualDto(
    Guid Id,
    DateTimeOffset Fecha,
    Guid CuentaId,
    string CuentaNombre,
    string Categoria,
    decimal Monto,
    string? Nota,
    Guid? UsuarioId,
    DateTimeOffset RegistradoEn,
    bool Anulado,
    DateTimeOffset? AnuladoEn,
    Guid? AnuladoPorUsuarioId,
    string? MotivoAnulacion)
{
    public static EgresoManualDto Desde(MovimientoDeDinero egreso, MovimientoDeDinero? anulacion, IReadOnlyDictionary<Guid, string> cuentas) =>
        new(
            egreso.OrigenId,
            egreso.Fecha,
            egreso.CuentaId,
            cuentas.GetValueOrDefault(egreso.CuentaId, string.Empty),
            egreso.Categoria,
            egreso.Monto,
            egreso.Descripcion,
            egreso.UsuarioId,
            egreso.CreadoEn,
            anulacion is not null,
            anulacion?.Fecha,
            anulacion?.UsuarioId,
            anulacion?.Descripcion);
}

/// <param name="Fecha">Día del gasto (Argentina); null = hoy. No puede ser futuro.</param>
/// <param name="OperacionId">Id del envío que puso la pantalla (opcional): repetirlo no registra de nuevo (<see cref="OperacionesUnicas"/>).</param>
public sealed record RegistrarGastoCommand(
    DateOnly? Fecha, Guid? CuentaId, string? Categoria, decimal? Monto, string? Nota, Guid? OperacionId = null);

/// <param name="Fecha">Día del retiro (Argentina); null = hoy. No puede ser futuro.</param>
/// <param name="OperacionId">Id del envío que puso la pantalla (opcional): repetirlo no registra de nuevo (<see cref="OperacionesUnicas"/>).</param>
public sealed record RegistrarRetiroCommand(
    DateOnly? Fecha, Guid? CuentaId, decimal? Monto, string? Nota, Guid? OperacionId = null);

public sealed record AnularEgresoManualCommand(Guid Id, string? Motivo);

/// <param name="OperacionId">Id del envío que puso la pantalla (opcional): repetirlo no registra de nuevo (<see cref="OperacionesUnicas"/>).</param>
public sealed record RegistrarTransferenciaCommand(
    Guid? CuentaOrigenId, Guid? CuentaDestinoId, decimal? Monto, string? Nota, Guid? OperacionId = null);

/// <param name="Id">Id de la transferencia (el id de origen de sus dos movimientos).</param>
public sealed record TransferenciaDto(
    Guid Id,
    DateTimeOffset Fecha,
    Guid CuentaOrigenId,
    string CuentaOrigenNombre,
    Guid CuentaDestinoId,
    string CuentaDestinoNombre,
    decimal Monto,
    string? Nota,
    Guid? UsuarioId);

/// <param name="Desde">Primer día incluido (Argentina); null = sin límite.</param>
/// <param name="Hasta">Último día incluido (Argentina); null = sin límite.</param>
/// <param name="Categoria">Solo gastos: una categoría del catálogo.</param>
public sealed record ListarEgresosManualesQuery(
    DateOnly? Desde, DateOnly? Hasta, string? Categoria, Guid? CuentaId, PageRequest Pagina);

/// <summary>Validaciones y reglas compartidas por gastos, retiros y transferencias.</summary>
public static class EgresosManuales
{
    public const decimal MontoMaximo = ItemDePresupuesto.MontoMaximo;
    public const int LargoMaximoNota = 300;
    public const int LargoMinimoMotivo = 3;
    public const int LargoMaximoMotivo = 300;

    /// <summary>Mayor a cero, hasta 2 decimales y sin superar 99.999.999,99.</summary>
    public static bool MontoEsValido(decimal monto) => monto > 0 && monto <= MontoMaximo && decimal.Round(monto, 2) == monto;

    public static bool NotaEsValida(string? nota) => (nota?.Trim().Length ?? 0) <= LargoMaximoNota;

    public static bool MotivoEsValido(string? motivo) => (motivo?.Trim().Length ?? 0) is >= LargoMinimoMotivo and <= LargoMaximoMotivo;

    public static Error Invalido(string codigo, string mensaje) => new(TipoError.Validacion, codigo, mensaje);

    public static Error MontoInvalido() => Invalido(
        "monto_invalido", "El monto es obligatorio, mayor a cero, con hasta 2 decimales y no puede superar 99.999.999,99.");

    public static Error NotaInvalida() => Invalido("nota_invalida", $"La nota admite hasta {LargoMaximoNota} caracteres.");

    public static DateOnly Hoy(DateTimeOffset ahora) =>
        DateOnly.FromDateTime(ahora.ToOffset(ListarMovimientosDeDineroHandler.HusoHorario).DateTime);

    /// <summary>Hoy: el momento de la carga. Un día anterior: las 12:00 de Argentina de ese día (en UTC).</summary>
    public static DateTimeOffset MomentoDelDia(DateOnly dia, DateTimeOffset ahora) =>
        dia == Hoy(ahora)
            ? ahora
            : new DateTimeOffset(dia.ToDateTime(new TimeOnly(12, 0)), ListarMovimientosDeDineroHandler.HusoHorario).ToUniversalTime();

    /// <summary>Cuenta obligatoria, monto, nota y fecha no futura (en ese orden).</summary>
    public static Error? Validar(DateOnly? fecha, Guid? cuentaId, decimal? monto, string? nota, DateTimeOffset ahora)
    {
        if (cuentaId is not { } id || id == Guid.Empty)
        {
            return Invalido("cuenta_obligatoria", "Elegí la cuenta.");
        }

        if (monto is not { } valor || !MontoEsValido(valor))
        {
            return MontoInvalido();
        }

        if (!NotaEsValida(nota))
        {
            return NotaInvalida();
        }

        if (fecha is { } dia && dia > Hoy(ahora))
        {
            return Invalido("fecha_invalida", "La fecha no puede ser posterior a hoy.");
        }

        return null;
    }

    public static async Task<IReadOnlyDictionary<Guid, string>> NombresDeCuentasAsync(IFinanzasRepositorio finanzas, CancellationToken ct) =>
        (await finanzas.ListarCuentasAsync(ct)).ToDictionary(c => c.Id, c => c.Nombre);

    /// <summary>
    /// Registra el egreso de un gasto o retiro nuevo en una transacción y lo devuelve. Con <paramref name="operacionId"/>, una
    /// sola vez: el mismo envío repetido devuelve el que ya está (con su anulación, si la tiene).
    /// </summary>
    internal static async Task<Resultado<EgresoManualDto>> RegistrarAsync(
        OperacionesUnicas operaciones,
        Guid? operacionId,
        string tipoDeOperacion,
        object contenido,
        IFinanzasRepositorio finanzas,
        RegistradorDeMovimientosDeDinero registrador,
        string origen,
        Guid cuentaId,
        string categoria,
        decimal monto,
        string? nota,
        Guid? usuarioId,
        DateTimeOffset fecha,
        DateTimeOffset ahora,
        CancellationToken ct) =>
        await finanzas.EjecutarEnTransaccionAsync(
            transaccion => operaciones.EjecutarAsync(
                operacionId,
                tipoDeOperacion,
                contenido,
                egreso => egreso.Id,
                async (id, token) => Resultado<EgresoManualDto>.Ok(await ArmarAsync(finanzas, origen, id, token)),
                async token =>
                {
                    var id = Guid.CreateVersion7();
                    var error = await registrador.RegistrarEgresoEnCuentaAsync(
                        cuentaId, monto, categoria, origen, id, nota, usuarioId, fecha, token, registradoEn: ahora);
                    if (error is not null)
                    {
                        return Resultado<EgresoManualDto>.Falla(error);
                    }

                    await finanzas.GuardarCambiosAsync(token);
                    return Resultado<EgresoManualDto>.Ok(await ArmarAsync(finanzas, origen, id, token));
                },
                transaccion),
            ct);

    private static async Task<EgresoManualDto> ArmarAsync(
        IFinanzasRepositorio finanzas, string origen, Guid id, CancellationToken ct) =>
        EgresoManualDto.Desde(
            (await finanzas.ObtenerMovimientoAsync(origen, id, TiposDeMovimientoDeDinero.Egreso, ct))!,
            await finanzas.ObtenerMovimientoAsync(origen, id, TiposDeMovimientoDeDinero.Ingreso, ct),
            await NombresDeCuentasAsync(finanzas, ct));
}

/// <summary>
/// Gasto operativo (<c>POST /finanzas/gastos</c>, <c>finanzas.gastos</c>): egreso con origen <c>gasto</c> en la cuenta
/// elegida. Validaciones (400): <c>cuenta_obligatoria</c>, <c>categoria_invalida</c> (fuera del catálogo
/// <see cref="CategoriasDeGasto"/>), <c>monto_invalido</c>, <c>nota_invalida</c> (más de 300), <c>fecha_invalida</c>
/// (futura), <c>cuenta_inexistente</c>; 409 <c>cuenta_inactiva</c>. No valida el saldo (puede haber historia incompleta).
/// </summary>
public sealed class RegistrarGastoHandler(
    OperacionesUnicas operaciones,
    IFinanzasRepositorio finanzas,
    RegistradorDeMovimientosDeDinero registrador,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<EgresoManualDto>> HandleAsync(RegistrarGastoCommand comando, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (EgresosManuales.Validar(comando.Fecha, comando.CuentaId, comando.Monto, comando.Nota, ahora) is { } error)
        {
            return Resultado<EgresoManualDto>.Falla(error);
        }

        var categoria = comando.Categoria?.Trim();
        if (!CategoriasDeGasto.EsValida(categoria))
        {
            return Resultado<EgresoManualDto>.Falla(EgresosManuales.Invalido(
                "categoria_invalida", $"Elegí una categoría: {string.Join(", ", CategoriasDeGasto.Todas)}."));
        }

        var dia = comando.Fecha ?? EgresosManuales.Hoy(ahora);
        return await EgresosManuales.RegistrarAsync(
            operaciones,
            comando.OperacionId,
            TiposDeOperacion.Gasto,
            comando with { OperacionId = null },
            finanzas,
            registrador,
            OrigenesDeMovimientoDeDinero.Gasto,
            comando.CuentaId!.Value,
            categoria!,
            comando.Monto!.Value,
            comando.Nota,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            EgresosManuales.MomentoDelDia(dia, ahora),
            ahora,
            ct);
    }
}

/// <summary>
/// Retiro por gasto personal (<c>POST /finanzas/retiros</c>, <c>finanzas.retiros</c>): egreso con origen <c>retiro</c> y
/// categoría "Retiro por gasto personal", separado de los gastos operativos. Mismas validaciones que el gasto (sin
/// categoría).
/// </summary>
public sealed class RegistrarRetiroHandler(
    OperacionesUnicas operaciones,
    IFinanzasRepositorio finanzas,
    RegistradorDeMovimientosDeDinero registrador,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<EgresoManualDto>> HandleAsync(RegistrarRetiroCommand comando, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (EgresosManuales.Validar(comando.Fecha, comando.CuentaId, comando.Monto, comando.Nota, ahora) is { } error)
        {
            return Resultado<EgresoManualDto>.Falla(error);
        }

        var dia = comando.Fecha ?? EgresosManuales.Hoy(ahora);
        return await EgresosManuales.RegistrarAsync(
            operaciones,
            comando.OperacionId,
            TiposDeOperacion.Retiro,
            comando with { OperacionId = null },
            finanzas,
            registrador,
            OrigenesDeMovimientoDeDinero.Retiro,
            comando.CuentaId!.Value,
            CategoriasDeMovimientoDeDinero.RetiroPersonal,
            comando.Monto!.Value,
            comando.Nota,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            EgresosManuales.MomentoDelDia(dia, ahora),
            ahora,
            ct);
    }
}

/// <summary>
/// Anula un gasto o un retiro (<c>POST /finanzas/gastos/{id}/anular</c> o <c>/retiros/{id}/anular</c>) con motivo (3 a
/// 300; 400 <c>motivo_obligatorio</c> / <c>motivo_invalido</c>): registra el movimiento contrario (ingreso en la misma
/// cuenta, mismo monto y categoría, descripción = motivo) con <see cref="RegistradorDeMovimientosDeDinero.RevertirAsync"/>;
/// nada se borra. En una transacción con el egreso bloqueado (<c>FOR UPDATE</c>): dos anulaciones simultáneas no
/// duplican. 404 <c>gasto_inexistente</c> / <c>retiro_inexistente</c>; 409 <c>gasto_ya_anulado</c> /
/// <c>retiro_ya_anulado</c>.
/// </summary>
public sealed class AnularEgresoManualHandler(
    IFinanzasRepositorio finanzas,
    RegistradorDeMovimientosDeDinero registrador,
    Common.Multilocal.ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<EgresoManualDto>> HandleAsync(string origen, AnularEgresoManualCommand comando, CancellationToken ct)
    {
        if (origen is not (OrigenesDeMovimientoDeDinero.Gasto or OrigenesDeMovimientoDeDinero.Retiro))
        {
            throw new ArgumentException("Solo se anulan gastos y retiros.", nameof(origen));
        }

        if (string.IsNullOrWhiteSpace(comando.Motivo))
        {
            return Resultado<EgresoManualDto>.Falla(EgresosManuales.Invalido("motivo_obligatorio", "Escribí el motivo de la anulación."));
        }

        if (!EgresosManuales.MotivoEsValido(comando.Motivo))
        {
            return Resultado<EgresoManualDto>.Falla(EgresosManuales.Invalido(
                "motivo_invalido",
                $"El motivo tiene que tener entre {EgresosManuales.LargoMinimoMotivo} y {EgresosManuales.LargoMaximoMotivo} caracteres."));
        }

        return await finanzas.EjecutarEnTransaccionAsync(token => AnularAsync(origen, comando, token), ct);
    }

    private async Task<Resultado<EgresoManualDto>> AnularAsync(string origen, AnularEgresoManualCommand comando, CancellationToken ct)
    {
        var nombre = origen == OrigenesDeMovimientoDeDinero.Gasto ? "gasto" : "retiro";
        await finanzas.BloquearMovimientoAsync(origen, comando.Id, TiposDeMovimientoDeDinero.Egreso, ct);
        var egreso = await finanzas.ObtenerMovimientoAsync(origen, comando.Id, TiposDeMovimientoDeDinero.Egreso, ct);
        if (egreso is null || egreso.LocalId != local.LocalId)
        {
            return Resultado<EgresoManualDto>.Falla(new Error(
                TipoError.NoEncontrado, $"{nombre}_inexistente", $"El {nombre} no existe."));
        }

        if (await finanzas.ObtenerMovimientoAsync(origen, comando.Id, TiposDeMovimientoDeDinero.Ingreso, ct) is not null)
        {
            return Resultado<EgresoManualDto>.Falla(new Error(
                TipoError.Conflicto, $"{nombre}_ya_anulado", $"El {nombre} ya está anulado."));
        }

        var error = await registrador.RevertirAsync(
            origen,
            comando.Id,
            TiposDeMovimientoDeDinero.Egreso,
            comando.Motivo!.Trim(),
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            ct);
        if (error is not null)
        {
            return Resultado<EgresoManualDto>.Falla(error);
        }

        await finanzas.GuardarCambiosAsync(ct);
        var anulacion = await finanzas.ObtenerMovimientoAsync(origen, comando.Id, TiposDeMovimientoDeDinero.Ingreso, ct);
        return Resultado<EgresoManualDto>.Ok(
            EgresoManualDto.Desde(egreso, anulacion, await EgresosManuales.NombresDeCuentasAsync(finanzas, ct)));
    }
}

/// <summary>
/// Gastos o retiros paginados, el más nuevo primero, con su anulación (<c>GET /finanzas/gastos</c> y
/// <c>/finanzas/retiros</c>, <c>finanzas.ver</c>). Filtros: <c>desde</c>/<c>hasta</c> (días de Argentina, inclusive),
/// <c>categoria</c> (solo gastos, del catálogo) y <c>cuentaId</c>. 400 <c>rango_invalido</c> o <c>categoria_invalida</c>.
/// </summary>
public sealed class ListarEgresosManualesHandler(IFinanzasRepositorio finanzas)
{
    public async Task<Resultado<PagedResult<EgresoManualDto>>> HandleAsync(
        string origen, ListarEgresosManualesQuery consulta, CancellationToken ct)
    {
        if (consulta.Desde is { } d && consulta.Hasta is { } h && d > h)
        {
            return Resultado<PagedResult<EgresoManualDto>>.Falla(
                TipoError.Validacion, "rango_invalido", "La fecha \"desde\" no puede ser posterior a \"hasta\".");
        }

        var categoria = string.IsNullOrWhiteSpace(consulta.Categoria) ? null : consulta.Categoria.Trim();
        if (categoria is not null && (origen != OrigenesDeMovimientoDeDinero.Gasto || !CategoriasDeGasto.EsValida(categoria)))
        {
            return Resultado<PagedResult<EgresoManualDto>>.Falla(
                TipoError.Validacion, "categoria_invalida", "La categoría no existe.");
        }

        var desde = consulta.Desde is { } inicio ? ListarMovimientosDeDineroHandler.InicioDelDia(inicio) : (DateTimeOffset?)null;
        var hasta = consulta.Hasta is { } fin && fin < DateOnly.MaxValue
            ? ListarMovimientosDeDineroHandler.InicioDelDia(fin.AddDays(1))
            : (DateTimeOffset?)null;
        var pagina = await finanzas.ListarEgresosManualesAsync(
            new FiltroDeEgresosManuales(origen, desde, hasta, categoria, consulta.CuentaId), consulta.Pagina, ct);
        var cuentas = await EgresosManuales.NombresDeCuentasAsync(finanzas, ct);
        return Resultado<PagedResult<EgresoManualDto>>.Ok(new PagedResult<EgresoManualDto>(
            pagina.Items.Select(x => EgresoManualDto.Desde(x.Egreso, x.Anulacion, cuentas)).ToList(),
            pagina.Page,
            pagina.PageSize,
            pagina.TotalCount));
    }
}

/// <summary>
/// Transferencia entre cuentas (<c>POST /finanzas/transferencias</c>, <c>finanzas.gastos</c>; p. ej. depositar efectivo
/// en el banco): egreso en la cuenta origen e ingreso en la destino, categoría "Transferencia", origen
/// <c>transferencia</c> con el MISMO id (el de la transferencia), en una sola transacción. 400 <c>cuenta_obligatoria</c>,
/// <c>cuentas_iguales</c>, <c>monto_invalido</c>, <c>nota_invalida</c>, <c>cuenta_inexistente</c>; 409
/// <c>cuenta_inactiva</c>. No valida el saldo.
/// </summary>
public sealed class RegistrarTransferenciaHandler(
    OperacionesUnicas operaciones,
    IFinanzasRepositorio finanzas,
    RegistradorDeMovimientosDeDinero registrador,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<TransferenciaDto>> HandleAsync(RegistrarTransferenciaCommand comando, CancellationToken ct)
    {
        if (comando.CuentaOrigenId is not { } origenId || origenId == Guid.Empty
            || comando.CuentaDestinoId is not { } destinoId || destinoId == Guid.Empty)
        {
            return Resultado<TransferenciaDto>.Falla(EgresosManuales.Invalido("cuenta_obligatoria", "Elegí la cuenta de origen y la de destino."));
        }

        if (origenId == destinoId)
        {
            return Resultado<TransferenciaDto>.Falla(EgresosManuales.Invalido(
                "cuentas_iguales", "La cuenta de origen y la de destino tienen que ser distintas."));
        }

        if (comando.Monto is not { } monto || !EgresosManuales.MontoEsValido(monto))
        {
            return Resultado<TransferenciaDto>.Falla(EgresosManuales.MontoInvalido());
        }

        if (!EgresosManuales.NotaEsValida(comando.Nota))
        {
            return Resultado<TransferenciaDto>.Falla(EgresosManuales.NotaInvalida());
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        return await finanzas.EjecutarEnTransaccionAsync(
            transaccion => operaciones.EjecutarAsync(
                comando.OperacionId,
                TiposDeOperacion.Transferencia,
                comando with { OperacionId = null },
                transferencia => transferencia.Id,
                RecuperarAsync,
                RegistrarAsync,
                transaccion),
            ct);

        async Task<Resultado<TransferenciaDto>> RegistrarAsync(CancellationToken token)
        {
            var id = Guid.CreateVersion7();
            const string origen = OrigenesDeMovimientoDeDinero.Transferencia;
            const string categoria = CategoriasDeMovimientoDeDinero.Transferencia;
            // Las dos cuentas juntas, por id: transferencias cruzadas las toman en el mismo orden.
            await finanzas.CompartirCuentasAsync([origenId, destinoId], token);
            var error = await registrador.RegistrarEgresoEnCuentaAsync(
                            origenId, monto, categoria, origen, id, comando.Nota, usuarioId, ahora, token)
                        ?? await registrador.RegistrarIngresoEnCuentaAsync(
                            destinoId, monto, categoria, origen, id, comando.Nota, usuarioId, ahora, token);
            if (error is not null)
            {
                return Resultado<TransferenciaDto>.Falla(error);
            }

            await finanzas.GuardarCambiosAsync(token);
            var cuentas = await EgresosManuales.NombresDeCuentasAsync(finanzas, token);
            var nota = string.IsNullOrWhiteSpace(comando.Nota) ? null : comando.Nota.Trim();
            return Resultado<TransferenciaDto>.Ok(new TransferenciaDto(
                id,
                ahora,
                origenId,
                cuentas.GetValueOrDefault(origenId, string.Empty),
                destinoId,
                cuentas.GetValueOrDefault(destinoId, string.Empty),
                monto,
                nota,
                usuarioId));
        }
    }

    /// <summary>La transferencia ya registrada, a partir de sus dos movimientos.</summary>
    private async Task<Resultado<TransferenciaDto>> RecuperarAsync(Guid id, CancellationToken ct)
    {
        const string origen = OrigenesDeMovimientoDeDinero.Transferencia;
        var salida = (await finanzas.ObtenerMovimientoAsync(origen, id, TiposDeMovimientoDeDinero.Egreso, ct))!;
        var entrada = (await finanzas.ObtenerMovimientoAsync(origen, id, TiposDeMovimientoDeDinero.Ingreso, ct))!;
        var cuentas = await EgresosManuales.NombresDeCuentasAsync(finanzas, ct);
        return Resultado<TransferenciaDto>.Ok(new TransferenciaDto(
            id,
            salida.Fecha,
            salida.CuentaId,
            cuentas.GetValueOrDefault(salida.CuentaId, string.Empty),
            entrada.CuentaId,
            cuentas.GetValueOrDefault(entrada.CuentaId, string.Empty),
            salida.Monto,
            salida.Descripcion,
            salida.UsuarioId));
    }
}
