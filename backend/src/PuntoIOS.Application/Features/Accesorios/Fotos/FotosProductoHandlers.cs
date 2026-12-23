using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Accesorios.Fotos;

/// <summary>Archivo de una foto de accesorio con su tipo de contenido.</summary>
public sealed record ArchivoDeFotoProducto(Stream Contenido, string TipoContenido);

/// <summary>
/// Agrega una foto al producto, con la misma validación que las de los celulares: solo JPEG, PNG o WebP (reconocidos por
/// su contenido) y hasta 10 MB. Hasta 6 fotos por producto (409 <c>maximo_fotos</c>) y no con el producto archivado
/// (409 <c>producto_no_editable</c>). Exige el permiso de gestión del tipo del producto (S29b; el tipo no cambia entre
/// repuesto y no repuesto, así que basta con revisarlo antes de bloquear).
/// </summary>
public sealed class AgregarFotoProductoHandler(
    IProductoRepositorio productos,
    IAlmacenDeArchivos almacen,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<FotoProductoDto>> HandleAsync(Guid productoId, Stream contenido, long tamano, CancellationToken ct)
    {
        var existente = await productos.ObtenerPorIdAsync(productoId, ct);
        if (existente is null)
        {
            return Resultado<FotoProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, existente.Tipo, AccionSobreProducto.Gestionar) is { } prohibido)
        {
            return Resultado<FotoProductoDto>.Falla(prohibido);
        }

        if (tamano <= 0 || tamano > FotoProducto.TamanoMaximoBytes)
        {
            return Resultado<FotoProductoDto>.Falla(TipoError.Validacion, "foto_demasiado_grande", "Cada foto puede pesar hasta 10 MB.");
        }

        // Se lee entera (son 10 MB como máximo) para validar el formato real antes de guardarla.
        using var memoria = new MemoryStream();
        await contenido.CopyToAsync(memoria, ct);
        if (memoria.Length > FotoProducto.TamanoMaximoBytes)
        {
            return Resultado<FotoProductoDto>.Falla(TipoError.Validacion, "foto_demasiado_grande", "Cada foto puede pesar hasta 10 MB.");
        }

        var formato = FormatoDeImagen.Detectar(memoria.GetBuffer().AsSpan(0, (int)Math.Min(memoria.Length, FormatoDeImagen.BytesNecesarios)));
        if (formato is not { } f)
        {
            return Resultado<FotoProductoDto>.Falla(TipoError.Validacion, "formato_no_admitido", "La foto tiene que ser JPG, PNG o WebP.");
        }

        // El estado y la cantidad se controlan con el producto bloqueado: dos subidas a la vez no pasan del máximo.
        return await productos.EjecutarConProductoBloqueadoAsync(
            productoId, token => GuardarAsync(productoId, memoria, f.Extension, f.TipoContenido, token), ct);
    }

    private async Task<Resultado<FotoProductoDto>> GuardarAsync(
        Guid productoId, MemoryStream memoria, string extension, string tipoContenido, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(productoId, ct);
        if (producto is null)
        {
            return Resultado<FotoProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (!producto.EsEditable)
        {
            return Resultado<FotoProductoDto>.Falla(AccesorioValidacion.NoEditable(producto.Estado));
        }

        var actuales = await productos.ListarFotosAsync(productoId, ct);
        if (!producto.PuedeAgregarFoto(actuales.Count))
        {
            return Resultado<FotoProductoDto>.Falla(
                TipoError.Conflicto, "maximo_fotos", $"Cada accesorio admite hasta {Producto.MaximoFotos} fotos.");
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var foto = FotoProducto.Registrar(
            local.LocalId, productoId, extension, tipoContenido, memoria.Length, usuarioId, ahora, FotoProducto.SiguienteOrden(actuales));

        return await almacen.BorrarSiFallaAsync([foto.Ruta], async () =>
        {
            memoria.Position = 0;
            await almacen.GuardarAsync(foto.Ruta, memoria, ct);

            productos.AgregarFoto(foto);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId, EntidadesAuditadas.Producto, productoId, AccionesAuditadas.FotoAgregada, usuarioId, ahora));
            await productos.GuardarCambiosAsync(ct);

            return Resultado<FotoProductoDto>.Ok(FotoProductoDto.Desde(foto));
        });
    }
}

/// <summary>Fotos del producto, en su orden. Un repuesto exige repuestos.ver; cualquier otro, accesorios.ver (S29b).</summary>
public sealed class ListarFotosProductoHandler(IProductoRepositorio productos, ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<IReadOnlyList<FotoProductoDto>>> HandleAsync(Guid productoId, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(productoId, ct);
        if (producto is null)
        {
            return Resultado<IReadOnlyList<FotoProductoDto>>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Ver) is { } prohibido)
        {
            return Resultado<IReadOnlyList<FotoProductoDto>>.Falla(prohibido);
        }

        var fotos = await productos.ListarFotosAsync(productoId, ct);
        return Resultado<IReadOnlyList<FotoProductoDto>>.Ok(fotos.Select(FotoProductoDto.Desde).ToList());
    }
}

/// <summary>El archivo de una foto. Un repuesto exige repuestos.ver; cualquier otro, accesorios.ver (S29b).</summary>
public sealed class ObtenerFotoProductoHandler(
    IProductoRepositorio productos, IAlmacenDeArchivos almacen, ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<ArchivoDeFotoProducto>> HandleAsync(Guid productoId, Guid fotoId, CancellationToken ct)
    {
        if (await productos.ObtenerPorIdAsync(productoId, ct) is { } producto
            && AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Ver) is { } prohibido)
        {
            return Resultado<ArchivoDeFotoProducto>.Falla(prohibido);
        }

        var foto = await productos.ObtenerFotoAsync(productoId, fotoId, ct);
        var contenido = foto is null ? null : await almacen.AbrirAsync(foto.Ruta, ct);
        return foto is null || contenido is null
            ? Resultado<ArchivoDeFotoProducto>.Falla(TipoError.NoEncontrado, "foto_inexistente", "La foto no existe.")
            : Resultado<ArchivoDeFotoProducto>.Ok(new ArchivoDeFotoProducto(contenido, foto.TipoContenido));
    }
}

/// <summary>
/// Quita una foto (borrado lógico, con quién y cuándo). No con el producto archivado, y un producto publicado no puede
/// quedarse sin fotos (409 <c>faltan_fotos</c>). Exige el permiso de gestión del tipo del producto (S29b).
/// </summary>
public sealed class EliminarFotoProductoHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<bool>> HandleAsync(Guid productoId, Guid fotoId, CancellationToken ct) =>
        productos.EjecutarConProductoBloqueadoAsync(productoId, token => EliminarAsync(productoId, fotoId, token), ct);

    private async Task<Resultado<bool>> EliminarAsync(Guid productoId, Guid fotoId, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(productoId, ct);
        if (producto is null)
        {
            return Resultado<bool>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Gestionar) is { } prohibido)
        {
            return Resultado<bool>.Falla(prohibido);
        }

        var foto = await productos.ObtenerFotoAsync(productoId, fotoId, ct);
        if (foto is null)
        {
            return Resultado<bool>.Falla(TipoError.NoEncontrado, "foto_inexistente", "La foto no existe.");
        }

        if (!producto.EsEditable)
        {
            return Resultado<bool>.Falla(AccesorioValidacion.NoEditable(producto.Estado));
        }

        var cantidad = (await productos.ListarFotosAsync(productoId, ct)).Count;
        if (!producto.PuedeQuitarFoto(cantidad))
        {
            return Resultado<bool>.Falla(
                TipoError.Conflicto,
                "faltan_fotos",
                "Un accesorio publicado necesita al menos una foto: cargá otra antes de quitar esta, o pasalo a oculto.");
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        foto.Eliminar(usuarioId, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Producto,
            productoId,
            AccionesAuditadas.FotoEliminada,
            usuarioId,
            ahora,
            [new CambioDeCampo("foto", foto.Id.ToString(), null)]));
        await productos.GuardarCambiosAsync(ct);

        return Resultado<bool>.Ok(true);
    }
}

/// <summary>
/// Reordena las fotos: <paramref name="fotoIds"/> tiene que nombrar exactamente las fotos sin quitar (si no, 400
/// <c>orden_de_fotos_invalido</c>); la primera pasa a ser la portada. No con el producto archivado. Devuelve las fotos en
/// el orden nuevo. Si el orden no cambia no queda registro. Exige el permiso de gestión del tipo del producto (S29b).
/// </summary>
public sealed class ReordenarFotosProductoHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<IReadOnlyList<FotoProductoDto>>> HandleAsync(
        Guid productoId, IReadOnlyList<Guid>? fotoIds, CancellationToken ct) =>
        productos.EjecutarConProductoBloqueadoAsync(productoId, token => ReordenarAsync(productoId, fotoIds, token), ct);

    private async Task<Resultado<IReadOnlyList<FotoProductoDto>>> ReordenarAsync(
        Guid productoId, IReadOnlyList<Guid>? fotoIds, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(productoId, ct);
        if (producto is null)
        {
            return Resultado<IReadOnlyList<FotoProductoDto>>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Gestionar) is { } prohibido)
        {
            return Resultado<IReadOnlyList<FotoProductoDto>>.Falla(prohibido);
        }

        if (!producto.EsEditable)
        {
            return Resultado<IReadOnlyList<FotoProductoDto>>.Falla(AccesorioValidacion.NoEditable(producto.Estado));
        }

        var actuales = await productos.ListarFotosAsync(productoId, ct);
        if (fotoIds is null || !FotoProducto.EsOrdenValido(actuales.Select(f => f.Id).ToList(), fotoIds))
        {
            return Resultado<IReadOnlyList<FotoProductoDto>>.Falla(
                TipoError.Validacion,
                "orden_de_fotos_invalido",
                "El orden tiene que incluir todas las fotos del accesorio, una sola vez cada una. Recargá la ficha y probá de nuevo.");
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
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Producto,
                productoId,
                AccionesAuditadas.FotosReordenadas,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                [new CambioDeCampo("orden", antes, despues)]));
        }

        await productos.GuardarCambiosAsync(ct);

        return Resultado<IReadOnlyList<FotoProductoDto>>.Ok(nuevas.Select(FotoProductoDto.Desde).ToList());
    }
}
