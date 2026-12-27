using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Testeos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Testeos;

namespace PuntoIOS.Application.Features.Testeos;

/// <summary>
/// Inicia un testeo desde la ficha de una orden, un canje o un celular y devuelve el código del QR. El que hubiera quedado
/// sin usar de esa ficha deja de servir. 404 <c>ficha_inexistente</c>. El permiso lo exige el endpoint de cada ficha.
/// </summary>
public sealed class IniciarTesteoHandler(
    ITesteoRepositorio testeos, ILocalActual local, ICurrentUserAccessor usuarioActual, TimeProvider reloj)
{
    public async Task<Resultado<TesteoIniciadoDto>> HandleAsync(string origen, Guid origenId, CancellationToken ct)
    {
        var equipo = await testeos.DescribirEquipoAsync(origen, origenId, ct);
        if (equipo is null)
        {
            return Resultado<TesteoIniciadoDto>.Falla(TesteosErrores.FichaInexistente());
        }

        var codigo = CodigoDeTesteo.Generar();
        var testeo = Testeo.Iniciar(
            local.LocalId, origen, origenId, equipo, CodigoDeTesteo.Huella(codigo),
            usuarioActual.GetCurrentUser()?.UsuarioId, reloj.GetUtcNow());
        return await testeos.EjecutarEnTransaccionAsync(async token =>
        {
            await testeos.DescartarPendientesAsync(origen, origenId, token);
            testeos.Agregar(testeo);
            await testeos.GuardarCambiosAsync(token);
            return Resultado<TesteoIniciadoDto>.Ok(new TesteoIniciadoDto(testeo.Id, codigo, testeo.VenceEn));
        }, ct);
    }
}

/// <summary>Testeos completados de una ficha, del más nuevo al más viejo. 404 <c>ficha_inexistente</c>.</summary>
public sealed class ListarTesteosHandler(ITesteoRepositorio testeos)
{
    public async Task<Resultado<PagedResult<TesteoDto>>> HandleAsync(
        string origen, Guid origenId, PageRequest pagina, CancellationToken ct)
    {
        if (await testeos.DescribirEquipoAsync(origen, origenId, ct) is null)
        {
            return Resultado<PagedResult<TesteoDto>>.Falla(TesteosErrores.FichaInexistente());
        }

        var filas = await testeos.ListarCompletadosAsync(origen, origenId, pagina, ct);
        return Resultado<PagedResult<TesteoDto>>.Ok(new PagedResult<TesteoDto>(
            filas.Items.Select(TesteoDto.Desde).ToList(), filas.Page, filas.PageSize, filas.TotalCount));
    }
}

/// <summary>
/// El iPhone abre el testeo con el código (anónimo). 404 <c>testeo_no_disponible</c>, igual para un código mal escrito,
/// inexistente o vencido; 409 <c>testeo_ya_guardado</c>.
/// </summary>
public sealed class ConsultarTesteoHandler(ITesteoRepositorio testeos, TimeProvider reloj)
{
    public async Task<Resultado<TesteoPublicoDto>> HandleAsync(string? codigo, CancellationToken ct)
    {
        var testeo = CodigoDeTesteo.Normalizar(codigo) is { } normalizado
            ? await testeos.ObtenerPorHuellaAsync(CodigoDeTesteo.Huella(normalizado), ct)
            : null;
        return ReglaDeUso.Rechazo(testeo, reloj.GetUtcNow()) is { } error
            ? Resultado<TesteoPublicoDto>.Falla(error)
            : Resultado<TesteoPublicoDto>.Ok(new TesteoPublicoDto(testeo!.Equipo, testeo.VenceEn));
    }
}

public sealed record CompletarTesteoCommand(string? Codigo, IReadOnlyList<ResultadoDePrueba?>? Resultados, string? Notas);

/// <summary>
/// El iPhone manda el resultado (anónimo, una sola vez). 400 <c>resultados_invalidos</c> (prueba desconocida o repetida, o
/// resultado que no existe), <c>testeo_vacio</c> (nada probado) o <c>notas_invalidas</c>; 404 <c>testeo_no_disponible</c>;
/// 409 <c>testeo_ya_guardado</c>. Audita <c>testeo_completado</c> en la ficha, a nombre de quien lo inició.
/// </summary>
public sealed class CompletarTesteoHandler(ITesteoRepositorio testeos, IAuditoriaRepositorio auditoria, TimeProvider reloj)
{
    public async Task<Resultado<TesteoPublicoDto>> HandleAsync(CompletarTesteoCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (CodigoDeTesteo.Normalizar(comando.Codigo) is not { } codigo)
        {
            return Resultado<TesteoPublicoDto>.Falla(TesteosErrores.NoDisponible());
        }

        var resultados = new List<ResultadoDePrueba>();
        foreach (var resultado in comando.Resultados ?? [])
        {
            if (resultado is null
                || !PruebasDeTesteo.Existe(resultado.Codigo)
                || !ResultadosDePrueba.Existe(resultado.Resultado)
                || resultados.Any(r => r.Codigo == resultado.Codigo))
            {
                return Resultado<TesteoPublicoDto>.Falla(TesteosErrores.ResultadosInvalidos());
            }

            resultados.Add(resultado);
        }

        if (resultados.All(r => r.Resultado == ResultadosDePrueba.SinProbar))
        {
            return Resultado<TesteoPublicoDto>.Falla(TesteosErrores.Vacio());
        }

        var notas = string.IsNullOrWhiteSpace(comando.Notas) ? null : comando.Notas.Trim();
        if (notas is { Length: > Testeo.LargoMaximoNotas })
        {
            return Resultado<TesteoPublicoDto>.Falla(TesteosErrores.Notas());
        }

        var huella = CodigoDeTesteo.Huella(codigo);
        return await testeos.EjecutarEnTransaccionAsync(async token =>
        {
            await testeos.BloquearPorHuellaAsync(huella, token);
            var testeo = await testeos.ObtenerPorHuellaAsync(huella, token);
            var ahora = reloj.GetUtcNow();
            if (ReglaDeUso.Rechazo(testeo, ahora) is { } error)
            {
                return Resultado<TesteoPublicoDto>.Falla(error);
            }

            testeo!.Completar(resultados, notas, ahora);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                testeo.LocalId, testeo.Origen, testeo.OrigenId, AccionesAuditadas.TesteoCompletado,
                testeo.IniciadoPorUsuarioId, ahora, Cambios(testeo)));
            await testeos.GuardarCambiosAsync(token);
            return Resultado<TesteoPublicoDto>.Ok(new TesteoPublicoDto(testeo.Equipo, testeo.VenceEn));
        }, ct);
    }

    private static IEnumerable<CambioDeCampo> Cambios(Testeo testeo) =>
        new[] { ResultadosDePrueba.Falla, ResultadosDePrueba.Anda, ResultadosDePrueba.SinProbar }
            .Select(r => new CambioDeCampo(
                r, null, string.Join(", ", testeo.Resultados.Where(p => p.Resultado == r).Select(p => TesteoDto.NombreDe(p.Codigo)))))
            .Where(c => c.Nuevo is { Length: > 0 });
}

internal static class ReglaDeUso
{
    /// <summary>
    /// Por qué no se puede usar el testeo, o null si se puede. "Ya se guardó" va antes que "venció": quien reintenta un
    /// envío que sí había llegado tiene que enterarse de que quedó.
    /// </summary>
    public static Error? Rechazo(Testeo? testeo, DateTimeOffset ahora) =>
        testeo is null ? TesteosErrores.NoDisponible()
        : testeo.CompletadoEn is not null ? TesteosErrores.YaGuardado()
        : testeo.Vencido(ahora) ? TesteosErrores.NoDisponible()
        : null;
}
