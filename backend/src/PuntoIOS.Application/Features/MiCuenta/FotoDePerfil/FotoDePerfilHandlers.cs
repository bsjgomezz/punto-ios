using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.MiCuenta.FotoDePerfil;

/// <summary>Reglas comunes de la foto de perfil (S23.8).</summary>
public static class ReglasDeFotoDePerfil
{
    /// <summary>Hasta 5 MB.</summary>
    public const long TamanoMaximoBytes = 5 * 1024 * 1024;

    public const string FotoInvalida = "foto_invalida";
    public const string FotoMuyGrande = "foto_muy_grande";
    public const string SinFoto = "sin_foto";

    internal static readonly Error ErrorFotoInvalida =
        new(TipoError.Validacion, FotoInvalida, "La foto tiene que ser JPG, PNG o WebP.");

    internal static readonly Error ErrorFotoMuyGrande =
        new(TipoError.Validacion, FotoMuyGrande, "La foto puede pesar hasta 5 MB.");

    internal static readonly Error ErrorSinFoto =
        new(TipoError.NoEncontrado, SinFoto, "No tenés foto de perfil.");

    /// <summary>
    /// Clave nueva en el almacén para cada foto (nunca se reutiliza: así el reemplazo no pisa un archivo que alguien
    /// todavía está leyendo). La genera el sistema; nunca viene del nombre del archivo subido.
    /// </summary>
    internal static string NuevaClave(Guid cuentaId, string extension) =>
        $"cuentas/{cuentaId}/{Guid.CreateVersion7()}.{extension}";

    /// <summary>Tipo de contenido según la extensión de la clave (la extensión la puso el sistema al detectar el formato).</summary>
    internal static string TipoDeContenido(string clave) =>
        Path.GetExtension(clave).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg",
        };
}

/// <summary>
/// Sube o reemplaza la foto de perfil (<c>PUT /mi-cuenta/foto</c>). Solo JPEG, PNG o WebP, reconocidos por su contenido
/// (<see cref="FormatoDeImagen"/>, igual que las fotos de celulares y órdenes), hasta 5 MB: si no, 400
/// <c>foto_invalida</c> o <c>foto_muy_grande</c>. El archivo anterior se borra después de guardar el cambio. Auditado como
/// <c>foto_cambiada</c>.
/// </summary>
public sealed class CambiarFotoDePerfilHandler(
    ICuentaClienteRepositorio cuentas,
    IClienteRepositorio clientes,
    IAlmacenDeArchivos almacen,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    TimeProvider reloj)
{
    public async Task<Resultado<PerfilDto>> HandleAsync(string uid, Stream contenido, long tamano, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PerfilDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        if (tamano > ReglasDeFotoDePerfil.TamanoMaximoBytes)
        {
            return Resultado<PerfilDto>.Falla(ReglasDeFotoDePerfil.ErrorFotoMuyGrande);
        }

        if (tamano <= 0)
        {
            return Resultado<PerfilDto>.Falla(ReglasDeFotoDePerfil.ErrorFotoInvalida);
        }

        // Se lee entera (5 MB como máximo) para validar el formato real antes de guardarla.
        using var memoria = new MemoryStream();
        await contenido.CopyToAsync(memoria, ct);
        if (memoria.Length > ReglasDeFotoDePerfil.TamanoMaximoBytes)
        {
            return Resultado<PerfilDto>.Falla(ReglasDeFotoDePerfil.ErrorFotoMuyGrande);
        }

        var formato = FormatoDeImagen.Detectar(
            memoria.GetBuffer().AsSpan(0, (int)Math.Min(memoria.Length, FormatoDeImagen.BytesNecesarios)));
        if (formato is not { } f)
        {
            return Resultado<PerfilDto>.Falla(ReglasDeFotoDePerfil.ErrorFotoInvalida);
        }

        var ahora = reloj.GetUtcNow();
        var clave = ReglasDeFotoDePerfil.NuevaClave(cuenta.Id, f.Extension);
        var anterior = await almacen.BorrarSiFallaAsync([clave], async () =>
        {
            memoria.Position = 0;
            await almacen.GuardarAsync(clave, memoria, ct);

            var reemplazada = cuenta.CambiarFoto(clave, ahora);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.CuentaCliente,
                cuenta.Id,
                AccionesAuditadas.FotoCambiada,
                null,
                ahora,
                [new CambioDeCampo("foto", reemplazada, clave)]));
            await cuentas.GuardarCambiosAsync(ct);
            return reemplazada;
        });

        // Recién con el cambio guardado se borra el archivo anterior: si el guardado falla, la cuenta sigue con su foto.
        if (anterior is not null)
        {
            await almacen.EliminarAsync(anterior, ct);
        }

        return Resultado<PerfilDto>.Ok(await CuentaDelCliente.ArmarPerfilAsync(cuenta, clientes, ct));
    }
}

/// <summary>
/// Quita la foto de perfil (<c>DELETE /mi-cuenta/foto</c>) y borra el archivo. Sin foto no hace nada y devuelve el perfil
/// igual (idempotente). Auditado como <c>foto_quitada</c>.
/// </summary>
public sealed class QuitarFotoDePerfilHandler(
    ICuentaClienteRepositorio cuentas,
    IClienteRepositorio clientes,
    IAlmacenDeArchivos almacen,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    TimeProvider reloj)
{
    public async Task<Resultado<PerfilDto>> HandleAsync(string uid, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PerfilDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var anterior = cuenta.QuitarFoto();
        if (anterior is not null)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.CuentaCliente,
                cuenta.Id,
                AccionesAuditadas.FotoQuitada,
                null,
                reloj.GetUtcNow(),
                [new CambioDeCampo("foto", anterior, null)]));
            await cuentas.GuardarCambiosAsync(ct);
            await almacen.EliminarAsync(anterior, ct);
        }

        return Resultado<PerfilDto>.Ok(await CuentaDelCliente.ArmarPerfilAsync(cuenta, clientes, ct));
    }
}

/// <summary>El archivo de la foto y su tipo de contenido.</summary>
public sealed record ArchivoDeFotoDePerfil(Stream Contenido, string TipoContenido);

/// <summary>La foto de perfil (<c>GET /mi-cuenta/foto</c>); 404 <c>sin_foto</c> si no tiene o el archivo ya no está.</summary>
public sealed class ObtenerFotoDePerfilHandler(ICuentaClienteRepositorio cuentas, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeFotoDePerfil>> HandleAsync(string uid, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<ArchivoDeFotoDePerfil>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        if (cuenta.FotoClave is not { } clave || await almacen.AbrirAsync(clave, ct) is not { } contenido)
        {
            return Resultado<ArchivoDeFotoDePerfil>.Falla(ReglasDeFotoDePerfil.ErrorSinFoto);
        }

        return Resultado<ArchivoDeFotoDePerfil>.Ok(new ArchivoDeFotoDePerfil(contenido, ReglasDeFotoDePerfil.TipoDeContenido(clave)));
    }
}
