using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Application.Features.Canjes;

/// <summary>Archivo que llega en el formulario: su contenido y el tamaño que declaró quien lo manda.</summary>
public sealed record ArchivoEntrante(Stream Contenido, long Tamano);

/// <summary>Imagen ya leída entera y reconocida por su contenido (JPG, PNG o WebP). Quien la recibe la descarta.</summary>
public sealed record ImagenLeida(MemoryStream Contenido, string Extension, string TipoContenido);

/// <summary>
/// Lee una imagen del formulario de canje con la misma regla que las demás fotos del sistema: hasta 10 MB (se cuenta lo
/// que llega, no solo lo declarado) y formato reconocido por sus primeros bytes (<see cref="FormatoDeImagen"/>; HEIC no).
/// Responde <c>imagen_muy_grande</c> o <c>formato_no_admitido</c> con el <c>campo</c> indicado.
/// </summary>
internal static class LectorDeImagenesDeCanje
{
    public static async Task<Resultado<ImagenLeida>> LeerAsync(ArchivoEntrante archivo, string campo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archivo);
        if (archivo.Tamano > SolicitudDeCanje.TamanoMaximoImagenBytes)
        {
            return Resultado<ImagenLeida>.Falla(CanjesErrores.MuyGrande(campo));
        }

        var memoria = new MemoryStream();
        try
        {
            // Se copia como mucho un byte más que el máximo: alcanza para saber que se pasó sin leer el resto.
            var buffer = new byte[81920];
            int leidos;
            while ((leidos = await archivo.Contenido.ReadAsync(buffer, ct)) > 0)
            {
                await memoria.WriteAsync(buffer.AsMemory(0, leidos), ct);
                if (memoria.Length > SolicitudDeCanje.TamanoMaximoImagenBytes)
                {
                    await memoria.DisposeAsync();
                    return Resultado<ImagenLeida>.Falla(CanjesErrores.MuyGrande(campo));
                }
            }

            var cabecera = memoria.GetBuffer().AsSpan(0, (int)Math.Min(memoria.Length, FormatoDeImagen.BytesNecesarios));
            if (FormatoDeImagen.Detectar(cabecera) is not { } formato)
            {
                await memoria.DisposeAsync();
                return Resultado<ImagenLeida>.Falla(CanjesErrores.Formato(campo));
            }

            memoria.Position = 0;
            return Resultado<ImagenLeida>.Ok(new ImagenLeida(memoria, formato.Extension, formato.TipoContenido));
        }
        catch
        {
            await memoria.DisposeAsync();
            throw;
        }
    }
}
