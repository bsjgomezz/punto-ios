using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.Fotos;

/// <summary>
/// Agrega una foto al celular, con la misma validación que las fotos de las órdenes: solo JPEG, PNG o WebP (reconocidos
/// por su contenido, no por el nombre) y hasta 10 MB. Hasta 6 fotos por celular (409 <c>maximo_fotos</c>) y solo mientras
/// la ficha es editable (409 <c>celular_no_editable</c>). El archivo va al mismo almacén que las fotos de las órdenes.
/// </summary>
public sealed class AgregarFotoCelularHandler(
    ICelularRepositorio celulares,
    IAlmacenDeArchivos almacen,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<FotoCelularDto>> HandleAsync(Guid celularId, Stream contenido, long tamano, CancellationToken ct)
    {
        if (await celulares.ObtenerPorIdAsync(celularId, ct) is null)
        {
            return Resultado<FotoCelularDto>.Falla(CelularValidacion.Inexistente());
        }

        if (tamano <= 0 || tamano > FotoCelular.TamanoMaximoBytes)
        {
            return Resultado<FotoCelularDto>.Falla(TipoError.Validacion, "foto_demasiado_grande", "Cada foto puede pesar hasta 10 MB.");
        }

        // Se lee entera (son 10 MB como máximo) para validar el formato real antes de guardarla.
        using var memoria = new MemoryStream();
        await contenido.CopyToAsync(memoria, ct);
        if (memoria.Length > FotoCelular.TamanoMaximoBytes)
        {
            return Resultado<FotoCelularDto>.Falla(TipoError.Validacion, "foto_demasiado_grande", "Cada foto puede pesar hasta 10 MB.");
        }

        var formato = FormatoDeImagen.Detectar(memoria.GetBuffer().AsSpan(0, (int)Math.Min(memoria.Length, FormatoDeImagen.BytesNecesarios)));
        if (formato is not { } f)
        {
            return Resultado<FotoCelularDto>.Falla(TipoError.Validacion, "formato_no_admitido", "La foto tiene que ser JPG, PNG o WebP.");
        }

        // El estado y la cantidad se controlan con el celular bloqueado: dos subidas a la vez no pasan del máximo.
        return await celulares.EjecutarConCelularBloqueadoAsync(
            celularId, token => GuardarAsync(celularId, memoria, f.Extension, f.TipoContenido, token), ct);
    }

    private async Task<Resultado<FotoCelularDto>> GuardarAsync(
        Guid celularId, MemoryStream memoria, string extension, string tipoContenido, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(celularId, ct);
        if (celular is null)
        {
            return Resultado<FotoCelularDto>.Falla(CelularValidacion.Inexistente());
        }

        if (!celular.EsEditable)
        {
            return Resultado<FotoCelularDto>.Falla(CelularValidacion.NoEditable(celular.Estado));
        }

        var actuales = await celulares.ListarFotosAsync(celularId, ct);
        if (!celular.PuedeAgregarFoto(actuales.Count))
        {
            return Resultado<FotoCelularDto>.Falla(
                TipoError.Conflicto, "maximo_fotos", $"Cada celular admite hasta {CelularEnVenta.MaximoFotos} fotos.");
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var foto = FotoCelular.Registrar(
            local.LocalId, celularId, extension, tipoContenido, memoria.Length, usuarioId, ahora, FotoCelular.SiguienteOrden(actuales));

        return await almacen.BorrarSiFallaAsync([foto.Ruta], async () =>
        {
            memoria.Position = 0;
            await almacen.GuardarAsync(foto.Ruta, memoria, ct);

            celulares.AgregarFoto(foto);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId, EntidadesAuditadas.Celular, celularId, AccionesAuditadas.FotoAgregada, usuarioId, ahora));
            await celulares.GuardarCambiosAsync(ct);

            return Resultado<FotoCelularDto>.Ok(FotoCelularDto.Desde(foto));
        });
    }
}

public sealed class ListarFotosCelularHandler(ICelularRepositorio celulares)
{
    public async Task<Resultado<IReadOnlyList<FotoCelularDto>>> HandleAsync(Guid celularId, CancellationToken ct)
    {
        if (await celulares.ObtenerPorIdAsync(celularId, ct) is null)
        {
            return Resultado<IReadOnlyList<FotoCelularDto>>.Falla(CelularValidacion.Inexistente());
        }

        var fotos = await celulares.ListarFotosAsync(celularId, ct);
        return Resultado<IReadOnlyList<FotoCelularDto>>.Ok(fotos.Select(FotoCelularDto.Desde).ToList());
    }
}

public sealed record ArchivoDeFotoCelular(Stream Contenido, string TipoContenido);

public sealed class ObtenerFotoCelularHandler(ICelularRepositorio celulares, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeFotoCelular>> HandleAsync(Guid celularId, Guid fotoId, CancellationToken ct)
    {
        var foto = await celulares.ObtenerFotoAsync(celularId, fotoId, ct);
        var contenido = foto is null ? null : await almacen.AbrirAsync(foto.Ruta, ct);
        return foto is null || contenido is null
            ? Resultado<ArchivoDeFotoCelular>.Falla(TipoError.NoEncontrado, "foto_inexistente", "La foto no existe.")
            : Resultado<ArchivoDeFotoCelular>.Ok(new ArchivoDeFotoCelular(contenido, foto.TipoContenido));
    }
}

/// <summary>
/// Quita una foto (borrado lógico: el archivo y el registro quedan, con quién y cuándo). Solo mientras la ficha es
/// editable, y un celular publicado (disponible) no puede quedarse sin fotos (409 <c>faltan_fotos</c>).
/// </summary>
public sealed class EliminarFotoCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<bool>> HandleAsync(Guid celularId, Guid fotoId, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(celularId, token => EliminarAsync(celularId, fotoId, token), ct);

    private async Task<Resultado<bool>> EliminarAsync(Guid celularId, Guid fotoId, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(celularId, ct);
        if (celular is null)
        {
            return Resultado<bool>.Falla(CelularValidacion.Inexistente());
        }

        var foto = await celulares.ObtenerFotoAsync(celularId, fotoId, ct);
        if (foto is null)
        {
            return Resultado<bool>.Falla(TipoError.NoEncontrado, "foto_inexistente", "La foto no existe.");
        }

        if (!celular.EsEditable)
        {
            return Resultado<bool>.Falla(CelularValidacion.NoEditable(celular.Estado));
        }

        var cantidad = (await celulares.ListarFotosAsync(celularId, ct)).Count;
        if (!celular.PuedeQuitarFoto(cantidad))
        {
            return Resultado<bool>.Falla(
                TipoError.Conflicto,
                "faltan_fotos",
                "Un celular publicado necesita al menos una foto: cargá otra antes de quitar esta, o pasalo a borrador u oculto.");
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        foto.Eliminar(usuarioId, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Celular,
            celularId,
            AccionesAuditadas.FotoEliminada,
            usuarioId,
            ahora,
            [new CambioDeCampo("foto", foto.Id.ToString(), null)]));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<bool>.Ok(true);
    }
}

/// <summary>
/// Reordena las fotos del celular: <paramref name="fotoIds"/> tiene que nombrar exactamente sus fotos sin quitar (ni una
/// de menos, ni una de más, ni repetidas; si no, 400 <c>orden_de_fotos_invalido</c>) y la primera pasa a ser la foto
/// principal. Solo mientras la ficha es editable (409 <c>celular_no_editable</c>), con el celular bloqueado. Devuelve las
/// fotos en el orden nuevo. Si el orden visible no cambia no queda registro en el historial.
/// </summary>
public sealed class ReordenarFotosCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<IReadOnlyList<FotoCelularDto>>> HandleAsync(
        Guid celularId, IReadOnlyList<Guid>? fotoIds, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(celularId, token => ReordenarAsync(celularId, fotoIds, token), ct);

    private async Task<Resultado<IReadOnlyList<FotoCelularDto>>> ReordenarAsync(
        Guid celularId, IReadOnlyList<Guid>? fotoIds, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(celularId, ct);
        if (celular is null)
        {
            return Resultado<IReadOnlyList<FotoCelularDto>>.Falla(CelularValidacion.Inexistente());
        }

        if (!celular.EsEditable)
        {
            return Resultado<IReadOnlyList<FotoCelularDto>>.Falla(CelularValidacion.NoEditable(celular.Estado));
        }

        var actuales = await celulares.ListarFotosAsync(celularId, ct);
        if (fotoIds is null || !FotoCelular.EsOrdenValido(actuales.Select(f => f.Id).ToList(), fotoIds))
        {
            return Resultado<IReadOnlyList<FotoCelularDto>>.Falla(
                TipoError.Validacion,
                "orden_de_fotos_invalido",
                "El orden tiene que incluir todas las fotos del celular, una sola vez cada una. Recargá la ficha y probá de nuevo.");
        }

        var porId = actuales.ToDictionary(f => f.Id);
        var nuevas = fotoIds.Select(id => porId[id]).ToList();
        for (var i = 0; i < nuevas.Count; i++)
        {
            nuevas[i].CambiarOrden(i);
        }

        var antes = string.Join(",", actuales.Select(f => f.Id));
        var despues = string.Join(",", nuevas.Select(f => f.Id));
        if (antes != despues)
        {
            var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Celular,
                celularId,
                AccionesAuditadas.FotosReordenadas,
                usuarioId,
                reloj.GetUtcNow(),
                [new CambioDeCampo("orden", antes, despues)]));
        }

        await celulares.GuardarCambiosAsync(ct);

        return Resultado<IReadOnlyList<FotoCelularDto>>.Ok(nuevas.Select(FotoCelularDto.Desde).ToList());
    }
}
