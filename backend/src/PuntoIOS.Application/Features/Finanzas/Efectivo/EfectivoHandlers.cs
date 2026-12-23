using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Efectivo;

/// <param name="Esperado">Cuánto tenía que haber al contar.</param>
/// <param name="Diferencia">Contado − esperado: positivo sobró, negativo faltó.</param>
/// <param name="EsInicial">El primero: es el punto de partida, su diferencia no es algo que sobró o faltó.</param>
public sealed record ConteoDto(
    Guid Id,
    DateTimeOffset Fecha,
    decimal Esperado,
    decimal Contado,
    decimal Diferencia,
    bool EsInicial,
    string? Nota,
    Guid? UsuarioId,
    string? UsuarioNombre)
{
    private static ConteoDto Desde(ConteoDeEfectivo conteo, IReadOnlyDictionary<Guid, string> nombres) => new(
        conteo.Id,
        conteo.Fecha,
        conteo.Esperado,
        conteo.Contado,
        conteo.Diferencia,
        conteo.EsInicial,
        conteo.Nota,
        conteo.UsuarioId,
        conteo.UsuarioId is { } id ? nombres.GetValueOrDefault(id) : null);

    internal static async Task<IReadOnlyList<ConteoDto>> DesdeAsync(
        IReadOnlyList<ConteoDeEfectivo> conteos, IDirectorioDeUsuarios directorio, CancellationToken ct)
    {
        var nombres = await directorio.ObtenerNombresAsync(conteos.Select(c => c.UsuarioId).OfType<Guid>(), ct);
        return conteos.Select(c => Desde(c, nombres)).ToList();
    }

    internal static async Task<ConteoDto> DesdeAsync(ConteoDeEfectivo conteo, IDirectorioDeUsuarios directorio, CancellationToken ct) =>
        (await DesdeAsync([conteo], directorio, ct))[0];
}

/// <param name="TieneQueHaber">
/// El saldo de la cuenta de efectivo, siempre el verdadero: lo último contado + entró − salió, contando también lo que no ve
/// quien consulta.
/// </param>
/// <param name="Entro">Lo que entró después del último conteo (sin su ajuste); sin conteo, todo lo que entró.</param>
/// <param name="Salio">Igual que <paramref name="Entro"/>, con lo que salió.</param>
/// <param name="Movimientos">Esos movimientos, el más nuevo primero (hasta 200).</param>
/// <param name="CantidadDeMovimientos">Cuántos son en total.</param>
/// <param name="HayMovimientosOcultos">
/// Hay otros que no puede ver quien consulta (<see cref="MovimientosOcultos"/>): no están en la lista, ni en la cantidad, ni en
/// <paramref name="Entro"/> y <paramref name="Salio"/>.
/// </param>
public sealed record EfectivoDto(
    decimal TieneQueHaber,
    ConteoDto? UltimoConteo,
    decimal Entro,
    decimal Salio,
    IReadOnlyList<MovimientoDeDineroDto> Movimientos,
    int CantidadDeMovimientos,
    bool HayMovimientosOcultos);

/// <param name="Esperado">Lo que la pantalla mostró que tenía que haber.</param>
public sealed record ContarEfectivoCommand(decimal? Contado, decimal? Esperado, string? Nota);

/// <summary>
/// El efectivo del local (<c>GET /finanzas/efectivo</c>, <c>caja.operar</c>): lo que tiene que haber en el cajón, el último
/// conteo y lo que entró y salió desde ahí. Si el local no tiene cuenta de efectivo activa, todo en cero.
/// </summary>
public sealed class ObtenerEfectivoHandler(
    IConteoDeEfectivoRepositorio conteos,
    IFinanzasRepositorio finanzas,
    IDirectorioDeUsuarios directorio,
    ICurrentUserAccessor usuarioActual)
{
    public const int MaximoDeMovimientos = 200;

    public Task<EfectivoDto> HandleAsync(CancellationToken ct) => conteos.LeerJuntoAsync(LeerAsync, ct);

    private async Task<EfectivoDto> LeerAsync(CancellationToken ct)
    {
        if (await finanzas.ObtenerCuentaEfectivoAsync(ct) is not { } cuenta)
        {
            return new EfectivoDto(0m, null, 0m, 0m, [], 0, false);
        }

        var saldos = await finanzas.SaldosPorCuentaAsync(ct);
        var ultimo = await conteos.ObtenerUltimoAsync(cuenta.Id, ct);
        var ocultos = MovimientosOcultos.Para(usuarioActual);
        var totales = await conteos.TotalesDesdeAsync(cuenta.Id, ultimo, ocultos, ct);
        var hayOcultos = ocultos.Count > 0
            && (await conteos.TotalesDesdeAsync(cuenta.Id, ultimo, [], ct)).Cantidad > totales.Cantidad;
        var movimientos = await conteos.MovimientosDesdeAsync(cuenta.Id, ultimo, ocultos, MaximoDeMovimientos, ct);
        var nombres = new Dictionary<Guid, string> { [cuenta.Id] = cuenta.Nombre };
        return new EfectivoDto(
            saldos.GetValueOrDefault(cuenta.Id),
            ultimo is null ? null : await ConteoDto.DesdeAsync(ultimo, directorio, ct),
            totales.Entro,
            totales.Salio,
            movimientos.Select(m => MovimientoDeDineroDto.Desde(m, nombres)).ToList(),
            totales.Cantidad,
            hayOcultos);
    }
}

/// <summary>
/// Cuenta la plata del cajón (<c>POST /finanzas/efectivo/conteos</c>, <c>caja.operar</c>) en una transacción con la cuenta de
/// efectivo bloqueada: espera a los cobros en curso y lee el saldo recién después. Si hay diferencia anota el ajuste en el
/// libro y el saldo queda igual a lo contado: sobró = ingreso, faltó = egreso, origen <c>cierre</c> ("Ajuste de caja"). En el
/// primer conteo de la cuenta el origen es <c>efectivo_inicial</c> ("Efectivo inicial"). Errores: 400
/// <c>efectivo_contado_invalido</c> y <c>nota_invalida</c> (más de 300); 409 <c>cuenta_efectivo_inexistente</c> y
/// <c>cambio_el_efectivo</c>, con <c>tieneQueHaber</c>, si lo esperado que se mandó (o su falta) no es el saldo.
/// <para>
/// El mismo envío dos veces (misma persona, montos y nota, en menos de <see cref="VentanaDeRepetido"/> y sin movimientos en
/// el medio) guarda uno solo y devuelve ese: cuando está justo, lo esperado no cambia y no alcanza para darse cuenta.
/// </para>
/// </summary>
public sealed class ContarEfectivoHandler(
    IConteoDeEfectivoRepositorio conteos,
    IFinanzasRepositorio finanzas,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public static readonly TimeSpan VentanaDeRepetido = TimeSpan.FromMinutes(1);

    public async Task<Resultado<ConteoDto>> HandleAsync(ContarEfectivoCommand comando, CancellationToken ct)
    {
        if (comando.Contado is not { } contado || !ConteoDeEfectivo.ContadoEsValido(contado))
        {
            return Resultado<ConteoDto>.Falla(
                TipoError.Validacion,
                "efectivo_contado_invalido",
                "Escribí cuánta plata hay: de 0 a 99.999.999,99, con hasta 2 decimales.");
        }

        if (!ConteoDeEfectivo.NotaEsValida(comando.Nota))
        {
            return Resultado<ConteoDto>.Falla(
                TipoError.Validacion, "nota_invalida", $"La nota admite hasta {ConteoDeEfectivo.LargoMaximoNota} caracteres.");
        }

        return await finanzas.EjecutarEnTransaccionAsync(token => ContarAsync(comando, contado, token), ct);
    }

    private async Task<Resultado<ConteoDto>> ContarAsync(ContarEfectivoCommand comando, decimal contado, CancellationToken ct)
    {
        if (await finanzas.ObtenerCuentaEfectivoAsync(ct) is not { } cuenta)
        {
            return Resultado<ConteoDto>.Falla(
                TipoError.Conflicto, "cuenta_efectivo_inexistente", "El local no tiene una cuenta de efectivo activa.");
        }

        await conteos.BloquearCuentaAsync(cuenta.Id, ct);
        var ahora = reloj.GetUtcNow();
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ultimo = await conteos.ObtenerUltimoAsync(cuenta.Id, ct);
        if (ultimo is not null
            && EsElMismo(ultimo, comando, usuarioId, ahora)
            && (await conteos.TotalesDesdeAsync(cuenta.Id, ultimo, [], ct)).Cantidad == 0)
        {
            return Resultado<ConteoDto>.Ok(await ConteoDto.DesdeAsync(ultimo, directorio, ct));
        }

        var tieneQueHaber = (await finanzas.SaldosPorCuentaAsync(ct)).GetValueOrDefault(cuenta.Id);
        if (comando.Esperado != tieneQueHaber)
        {
            return Resultado<ConteoDto>.Falla(new Error(
                TipoError.Conflicto,
                "cambio_el_efectivo",
                "Cambió lo que tiene que haber en el cajón. Revisalo y volvé a guardar.",
                new Dictionary<string, object?> { ["tieneQueHaber"] = tieneQueHaber }));
        }

        var conteo = ConteoDeEfectivo.Contar(
            local.LocalId, cuenta.Id, tieneQueHaber, contado, esInicial: ultimo is null, comando.Nota, usuarioId, ahora);
        conteos.Agregar(conteo);
        if (conteo.Ajuste() is { } ajuste)
        {
            finanzas.AgregarMovimiento(ajuste);
        }

        await finanzas.GuardarCambiosAsync(ct);
        return Resultado<ConteoDto>.Ok(await ConteoDto.DesdeAsync(conteo, directorio, ct));
    }

    private static bool EsElMismo(ConteoDeEfectivo ultimo, ContarEfectivoCommand comando, Guid? usuarioId, DateTimeOffset ahora) =>
        ultimo.Contado == comando.Contado
        && ultimo.Esperado == comando.Esperado
        && ultimo.Nota == ConteoDeEfectivo.LimpiarNota(comando.Nota)
        && ultimo.UsuarioId == usuarioId
        && ahora - ultimo.Fecha < VentanaDeRepetido;
}

/// <summary>Los conteos del local (<c>GET /finanzas/efectivo/conteos</c>, <c>caja.operar</c>), paginados, el más nuevo primero.</summary>
public sealed class ListarConteosDeEfectivoHandler(IConteoDeEfectivoRepositorio conteos, IDirectorioDeUsuarios directorio)
{
    public async Task<PagedResult<ConteoDto>> HandleAsync(PageRequest pagina, CancellationToken ct)
    {
        var resultado = await conteos.ListarAsync(pagina, ct);
        return new PagedResult<ConteoDto>(
            await ConteoDto.DesdeAsync(resultado.Items, directorio, ct), resultado.Page, resultado.PageSize, resultado.TotalCount);
    }
}
