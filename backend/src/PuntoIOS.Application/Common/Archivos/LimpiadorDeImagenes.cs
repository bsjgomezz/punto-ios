using System.Buffers.Binary;
using System.Text;

namespace PuntoIOS.Application.Common.Archivos;

/// <summary>
/// Saca de una foto lo que no es la foto: la ubicación donde se tomó, el modelo y el número del teléfono, los comentarios y
/// las copias escondidas (EXIF, XMP, IPTC y lo que venga después del final). No la decodifica: copia los bloques que hacen a
/// la imagen y deja los demás afuera, así que los píxeles y los colores quedan idénticos. De los metadatos conserva solo la
/// orientación, para que una foto sacada de costado se siga viendo derecha.
/// <para>
/// Reconoce JPEG, PNG y WebP. Si algo no se entiende o no aparecen los píxeles, devuelve los bytes como vinieron: nunca rompe
/// una foto.
/// </para>
/// </summary>
public static class LimpiadorDeImagenes
{
    private const int SinGirar = 1;

    private static ReadOnlySpan<byte> FirmaPng => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> PrefijoExif => "Exif\0\0"u8;

    public static byte[] Limpiar(byte[] original) =>
        (FormatoDeImagen.Detectar(original)?.Extension switch
        {
            "jpg" => LimpiarJpeg(original),
            "png" => LimpiarPng(original),
            "webp" => LimpiarWebp(original),
            _ => null,
        }) ?? original;

    /// <summary>Un JPEG es una lista de segmentos (FF, marca, largo, datos); los píxeles van sueltos después de cada SOS.</summary>
    private static byte[]? LimpiarJpeg(ReadOnlySpan<byte> datos)
    {
        const byte inicioDePixeles = 0xDA, fin = 0xD9, jfif = 0xE0, exif = 0xE1, perfil = 0xE2, adobe = 0xEE, comentario = 0xFE;
        var salida = new MemoryStream(datos.Length);
        salida.Write(datos[..2]);
        var orientacion = SinGirar;
        var dondeOrientar = 2L;
        var hayPixeles = false;
        var i = 2;
        while (true)
        {
            if (i + 1 >= datos.Length || datos[i] != 0xFF)
            {
                return null;
            }

            var marca = datos[i + 1];
            if (marca == 0xFF)
            {
                i++; // relleno permitido entre segmentos
                continue;
            }

            if (marca == fin)
            {
                salida.Write(datos.Slice(i, 2));
                break;
            }

            if (i + 4 > datos.Length)
            {
                return null;
            }

            var largo = BinaryPrimitives.ReadUInt16BigEndian(datos[(i + 2)..]);
            if (largo < 2 || i + 2 + largo > datos.Length)
            {
                return null;
            }

            var segmento = datos.Slice(i, 2 + largo);
            var contenido = segmento[4..];
            if (marca == exif && contenido.StartsWith(PrefijoExif))
            {
                orientacion = LeerOrientacion(contenido[PrefijoExif.Length..]);
            }

            // Los datos de aplicación (E0 a EF) y los comentarios se descartan, menos los que cambian cómo se ven los colores.
            var esDeLaImagen = marca is not ((>= jfif and <= 0xEF) or comentario)
                || (marca == jfif && contenido.StartsWith("JFIF\0"u8))
                || (marca == perfil && contenido.StartsWith("ICC_PROFILE\0"u8))
                || marca == adobe;
            if (esDeLaImagen)
            {
                salida.Write(segmento);
                if (marca == jfif)
                {
                    dondeOrientar = salida.Length;
                }
            }

            i += segmento.Length;
            if (marca != inicioDePixeles)
            {
                continue;
            }

            hayPixeles = true;
            var desde = i;
            while (i < datos.Length && !(datos[i] == 0xFF && i + 1 < datos.Length && datos[i + 1] is not (0x00 or 0xFF or (>= 0xD0 and <= 0xD7))))
            {
                i++;
            }

            salida.Write(datos[desde..i]);
            if (i >= datos.Length)
            {
                break; // vino cortado: se guarda lo que hay
            }
        }

        if (!hayPixeles)
        {
            return null;
        }

        var limpio = salida.ToArray();
        if (orientacion == SinGirar)
        {
            return limpio;
        }

        byte[] tiff = [.. PrefijoExif, .. SoloOrientacion(orientacion)];
        var corte = (int)dondeOrientar;
        return [.. limpio.AsSpan(0, corte), 0xFF, exif, 0, (byte)(tiff.Length + 2), .. tiff, .. limpio.AsSpan(corte)];
    }

    /// <summary>Un PNG es la firma y una lista de trozos (largo, tipo, datos, suma) hasta IEND.</summary>
    private static byte[]? LimpiarPng(ReadOnlySpan<byte> datos)
    {
        var salida = new MemoryStream(datos.Length);
        salida.Write(FirmaPng);
        var orientacion = SinGirar;
        var despuesDeLaCabecera = 0;
        var hayPixeles = false;
        var i = FirmaPng.Length;
        while (true)
        {
            if (i + 12 > datos.Length)
            {
                return null;
            }

            var largo = BinaryPrimitives.ReadUInt32BigEndian(datos[i..]);
            if (largo > datos.Length - i - 12)
            {
                return null;
            }

            var trozo = datos.Slice(i, 12 + (int)largo);
            var tipo = Encoding.ASCII.GetString(trozo.Slice(4, 4));
            i += trozo.Length;
            if (tipo == "eXIf")
            {
                orientacion = LeerOrientacion(trozo.Slice(8, (int)largo));
            }

            if (tipo is "eXIf" or "tEXt" or "zTXt" or "iTXt" or "tIME")
            {
                continue;
            }

            salida.Write(trozo);
            hayPixeles |= tipo == "IDAT";
            if (tipo == "IHDR")
            {
                despuesDeLaCabecera = (int)salida.Length;
            }

            if (tipo == "IEND")
            {
                break;
            }
        }

        if (!hayPixeles)
        {
            return null;
        }

        var limpio = salida.ToArray();
        if (orientacion == SinGirar || despuesDeLaCabecera == 0)
        {
            return limpio;
        }

        byte[] contenido = [.. "eXIf"u8, .. SoloOrientacion(orientacion)];
        var nuevo = new byte[contenido.Length + 8];
        BinaryPrimitives.WriteInt32BigEndian(nuevo, contenido.Length - 4);
        contenido.CopyTo(nuevo, 4);
        BinaryPrimitives.WriteUInt32BigEndian(nuevo.AsSpan(contenido.Length + 4), SumaDeTrozo(contenido));
        return [.. limpio.AsSpan(0, despuesDeLaCabecera), .. nuevo, .. limpio.AsSpan(despuesDeLaCabecera)];
    }

    /// <summary>Un WebP es un RIFF: el largo total y una lista de bloques (tipo, largo, datos, relleno a par).</summary>
    private static byte[]? LimpiarWebp(ReadOnlySpan<byte> datos)
    {
        const byte tieneExif = 0x08, tieneXmp = 0x04;
        var total = BinaryPrimitives.ReadUInt32LittleEndian(datos[4..]);
        if (total < 4 || total > datos.Length - 8)
        {
            return null;
        }

        var fin = 8 + (int)total;
        var salida = new MemoryStream(datos.Length);
        salida.Write(datos[..12]);
        var orientacion = SinGirar;
        var banderas = -1;
        var hayPixeles = false;
        var i = 12;
        while (i < fin)
        {
            if (i + 8 > fin)
            {
                return null;
            }

            var largo = BinaryPrimitives.ReadUInt32LittleEndian(datos[(i + 4)..]);
            if (largo > fin - i - 8)
            {
                return null;
            }

            var conRelleno = Math.Min(8 + (int)largo + (int)(largo % 2), fin - i);
            var bloque = datos.Slice(i, conRelleno);
            i += conRelleno;
            if (bloque.StartsWith("EXIF"u8))
            {
                var exif = bloque.Slice(8, (int)largo);
                orientacion = LeerOrientacion(exif.StartsWith(PrefijoExif) ? exif[PrefijoExif.Length..] : exif);
                continue;
            }

            if (bloque.StartsWith("XMP "u8))
            {
                continue;
            }

            if (bloque.StartsWith("VP8X"u8) && largo > 0)
            {
                banderas = (int)salida.Length + 8;
            }

            salida.Write(bloque);
            hayPixeles |= bloque.StartsWith("VP8 "u8) || bloque.StartsWith("VP8L"u8) || bloque.StartsWith("ANMF"u8);
        }

        if (!hayPixeles)
        {
            return null;
        }

        // Sin el bloque VP8X el formato no admite metadatos: no hay orientación que conservar.
        var conOrientacion = orientacion != SinGirar && banderas >= 0;
        if (conOrientacion)
        {
            var tiff = SoloOrientacion(orientacion);
            salida.Write([.. "EXIF"u8, (byte)tiff.Length, 0, 0, 0, .. tiff]);
        }

        var limpio = salida.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(limpio.AsSpan(4), limpio.Length - 8);
        if (banderas >= 0)
        {
            limpio[banderas] = (byte)((limpio[banderas] & ~(tieneExif | tieneXmp)) | (conOrientacion ? tieneExif : 0));
        }

        return limpio;
    }

    /// <summary>La orientación (2 a 8) que dice el EXIF, o 1 si no la dice o no se entiende.</summary>
    private static int LeerOrientacion(ReadOnlySpan<byte> tiff)
    {
        const ushort etiqueta = 0x0112, tipoCorto = 3;
        if (tiff.Length < 8 || !(tiff.StartsWith("II*\0"u8) || tiff.StartsWith("MM\0*"u8)))
        {
            return SinGirar;
        }

        var bigEndian = tiff[0] == 'M';
        var tabla = Cuatro(tiff[4..], bigEndian);
        if (tabla > tiff.Length - 2)
        {
            return SinGirar;
        }

        var entradas = tiff[(int)tabla..];
        var cantidad = Dos(entradas, bigEndian);
        entradas = entradas[2..];
        for (var n = 0; n < cantidad && entradas.Length >= 12; n++, entradas = entradas[12..])
        {
            if (Dos(entradas, bigEndian) == etiqueta && Dos(entradas[2..], bigEndian) == tipoCorto)
            {
                return Dos(entradas[8..], bigEndian) is >= 2 and <= 8 and var valor ? valor : SinGirar;
            }
        }

        return SinGirar;

        static ushort Dos(ReadOnlySpan<byte> b, bool big) =>
            big ? BinaryPrimitives.ReadUInt16BigEndian(b) : BinaryPrimitives.ReadUInt16LittleEndian(b);

        static uint Cuatro(ReadOnlySpan<byte> b, bool big) =>
            big ? BinaryPrimitives.ReadUInt32BigEndian(b) : BinaryPrimitives.ReadUInt32LittleEndian(b);
    }

    /// <summary>Un EXIF con un solo dato: la orientación.</summary>
    private static byte[] SoloOrientacion(int orientacion) =>
        [.. "II*\0"u8, 8, 0, 0, 0, 1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, (byte)orientacion, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>La suma de control (CRC-32) que lleva cada trozo de un PNG.</summary>
    private static uint SumaDeTrozo(ReadOnlySpan<byte> contenido)
    {
        var suma = uint.MaxValue;
        foreach (var b in contenido)
        {
            suma ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                suma = (suma & 1) == 0 ? suma >> 1 : (suma >> 1) ^ 0xEDB88320u;
            }
        }

        return ~suma;
    }
}
