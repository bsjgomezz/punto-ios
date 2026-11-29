using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.CatalogoPublico.Puertos;
using PuntoIOS.Application.Features.Celulares.Fotos;

namespace PuntoIOS.Application.Features.CatalogoPublico;

/// <summary>
/// Catálogo público de celulares (S23): anónimo, sin cuenta. El local es el de <see cref="ILocalActual"/> (en la etapa 1,
/// el único local), que se pasa explícitamente al repositorio. Un equipo que no existe, es de otro local o no está
/// visible (borrador, oculto, vendido o archivado) responde siempre el mismo 404.
/// </summary>
public static class CatalogoPublicoErrores
{
    public const string EquipoNoDisponible = "equipo_no_disponible";

    public const string FotoInexistente = "foto_inexistente";

    internal static readonly Error NoDisponible =
        new(TipoError.NoEncontrado, EquipoNoDisponible, "Este equipo ya no está disponible.");

    internal static readonly Error SinFoto =
        new(TipoError.NoEncontrado, FotoInexistente, "La foto no existe.");
}

/// <summary>
/// Equipos visibles: disponibles primero, después reservados, y en cada grupo del más nuevo al más viejo. Sin paginar (el
/// filtrado es del lado del cliente), con un tope de <see cref="MaximoEquipos"/>.
/// </summary>
public sealed class ListarCatalogoPublicoHandler(ICatalogoPublicoRepositorio catalogo, ILocalActual local)
{
    public const int MaximoEquipos = 200;

    public async Task<Resultado<IReadOnlyList<CelularPublicoDto>>> HandleAsync(CancellationToken ct)
    {
        var publicados = await catalogo.ListarAsync(local.LocalId, MaximoEquipos, ct);
        return Resultado<IReadOnlyList<CelularPublicoDto>>.Ok(publicados.Select(CelularPublicoDto.Desde).ToList());
    }
}

public sealed class ObtenerCelularPublicoHandler(ICatalogoPublicoRepositorio catalogo, ILocalActual local)
{
    public async Task<Resultado<CelularPublicoDto>> HandleAsync(Guid celularId, CancellationToken ct)
    {
        var publicado = await catalogo.ObtenerAsync(local.LocalId, celularId, ct);
        return publicado is null
            ? Resultado<CelularPublicoDto>.Falla(CatalogoPublicoErrores.NoDisponible)
            : Resultado<CelularPublicoDto>.Ok(CelularPublicoDto.Desde(publicado));
    }
}

/// <summary>Archivo de una foto, solo si es de un equipo visible del local y no se quitó.</summary>
public sealed class ObtenerFotoPublicaHandler(ICatalogoPublicoRepositorio catalogo, IAlmacenDeArchivos almacen, ILocalActual local)
{
    public async Task<Resultado<ArchivoDeFotoCelular>> HandleAsync(Guid celularId, Guid fotoId, CancellationToken ct)
    {
        var foto = await catalogo.ObtenerFotoAsync(local.LocalId, celularId, fotoId, ct);
        var contenido = foto is null ? null : await almacen.AbrirAsync(foto.Ruta, ct);
        return foto is null || contenido is null
            ? Resultado<ArchivoDeFotoCelular>.Falla(CatalogoPublicoErrores.SinFoto)
            : Resultado<ArchivoDeFotoCelular>.Ok(new ArchivoDeFotoCelular(contenido, foto.TipoContenido));
    }
}
