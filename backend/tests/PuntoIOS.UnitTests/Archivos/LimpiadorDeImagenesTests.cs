using System.Buffers.Binary;
using System.Text;
using PuntoIOS.Application.Common.Archivos;

namespace PuntoIOS.UnitTests.Archivos;

/// <summary>Las fotos se guardan sin ubicación ni datos del teléfono, pero siguen derechas y con los mismos píxeles.</summary>
public class LimpiadorDeImagenesTests
{
    private const string Gps = "GPS-31.4201,-60.0000";

    // "Datos" de imagen con un FF escapado y un reinicio, para que recorrerlos no los confunda con el final.
    private static readonly byte[] Pixeles = [1, 2, 0xFF, 0x00, 3, 0xFF, 0xD3, 4, 5];

    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(6, false)]
    [InlineData(8, true)]
    public void Un_jpeg_queda_sin_metadatos_y_conserva_la_orientacion(int orientacion, bool bigEndian)
    {
        byte[] jfif = Segmento(0xE0, [.. "JFIF\0"u8, 1, 1, 0, 0, 1, 0, 1, 0, 0]);
        byte[] icc = Segmento(0xE2, [.. "ICC_PROFILE\0"u8, 1, 1, 9, 9]);
        byte[] tablas = [.. Segmento(0xDB, [7, 7, 7]), .. Segmento(0xC0, [8, 0, 1, 0, 1, 1])];
        byte[] imagen = [.. Segmento(0xDA, [1, 1, 0]), .. Pixeles, .. Segmento(0xC4, [6]), .. Segmento(0xDA, [2]), .. Pixeles, 0xFF, 0xD9];
        byte[] original =
        [
            0xFF, 0xD8, .. jfif,
            .. Segmento(0xE1, [.. "Exif\0\0"u8, .. Tiff(orientacion, bigEndian)]),
            .. Segmento(0xE1, Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/\0" + Gps)),
            .. icc, .. Segmento(0xE2, [.. "MPF\0"u8, .. Encoding.ASCII.GetBytes(Gps)]),
            .. Segmento(0xED, Encoding.ASCII.GetBytes(Gps)), .. Segmento(0xFE, Encoding.ASCII.GetBytes(Gps)),
            .. tablas, .. imagen,
            .. Encoding.ASCII.GetBytes("otra foto escondida al final " + Gps),
        ];

        var limpio = LimpiadorDeImagenes.Limpiar(original);

        Assert.Equal(-1, limpio.AsSpan().IndexOf(Encoding.ASCII.GetBytes("GPS")));
        byte[] orientada = orientacion == 1 ? [] : Segmento(0xE1, [.. "Exif\0\0"u8, .. SoloOrientacion(orientacion)]);
        Assert.Equal([0xFF, 0xD8, .. jfif, .. orientada, .. icc, .. tablas, .. imagen], limpio);
        Assert.Equal(limpio, LimpiadorDeImagenes.Limpiar(limpio)); // volver a pasar no cambia nada
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Un_png_queda_sin_metadatos_y_conserva_la_orientacion(int orientacion)
    {
        byte[] firma = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        byte[] cabecera = Trozo("IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0]);
        byte[] color = Trozo("iCCP", [1, 2, 3]);
        byte[] datos = [.. Trozo("IDAT", Pixeles), .. Trozo("IEND", [])];
        byte[] original =
        [
            .. firma, .. cabecera, .. color, .. Trozo("tEXt", Encoding.ASCII.GetBytes(Gps)), .. Trozo("iTXt", Encoding.ASCII.GetBytes(Gps)),
            .. Trozo("tIME", [7, 234, 12, 23, 1, 2, 3]), .. Trozo("eXIf", Tiff(orientacion, true)), .. datos, .. Encoding.ASCII.GetBytes(Gps),
        ];

        var limpio = LimpiadorDeImagenes.Limpiar(original);

        byte[] orientada = orientacion == 1 ? [] : Trozo("eXIf", SoloOrientacion(orientacion));
        Assert.Equal([.. firma, .. cabecera, .. orientada, .. color, .. datos], limpio);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void Un_webp_queda_sin_metadatos_y_conserva_la_orientacion(int orientacion)
    {
        byte[] Vp8x(byte banderas) => Bloque("VP8X", [banderas, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        byte[] datos = Bloque("VP8 ", [1, 2, 3]); // largo impar: lleva un byte de relleno
        byte[] color = Bloque("ICCP", [4, 5]);
        var original = Riff([.. Vp8x(0x2C), .. color, .. datos, .. Bloque("EXIF", Tiff(orientacion, false)), .. Bloque("XMP ", Encoding.ASCII.GetBytes(Gps))]);

        var limpio = LimpiadorDeImagenes.Limpiar([.. original, .. Encoding.ASCII.GetBytes(Gps)]);

        Assert.Equal(
            orientacion == 1
                ? Riff([.. Vp8x(0x20), .. color, .. datos])
                : Riff([.. Vp8x(0x28), .. color, .. datos, .. Bloque("EXIF", SoloOrientacion(orientacion))]),
            limpio);
    }

    [Fact]
    public void Lo_que_no_se_entiende_o_no_es_una_imagen_se_guarda_igual()
    {
        byte[][] raros =
        [
            [], [0xFF, 0xD8, 0xFF], [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 1, 2], [0xFF, 0xD8, 0xFF, 0xE1, 0, 0], [0xFF, 0xD8, 1, 2, 3, 4],
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4, 5, 6],
            [.. "RIFF"u8, 0xFF, 0xFF, 0xFF, 0xFF, .. "WEBPVP8 "u8, 0xFF, 0xFF, 0xFF, 0x7F], [.. "%PDF-1.7 GPS"u8],

            // Bien armados pero sin píxeles.
            [.. "RIFF"u8, 4, 0, 0, 0, .. "WEBP"u8, 1, 2], [0xFF, 0xD8, 0xFF, 0xFE, 0, 3, 9, 0xFF, 0xD9],
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Trozo("tEXt", [1]), .. Trozo("IEND", [])],
        ];

        Assert.All(raros, bytes => Assert.Equal(bytes, LimpiadorDeImagenes.Limpiar(bytes)));
    }

    [Fact]
    public void Un_exif_roto_no_rompe_la_foto()
    {
        foreach (byte[] exif in new byte[][] { [], [1], [.. "II*\0"u8, 0xFF, 0xFF, 0xFF, 0x7F], [.. "II*\0"u8, 8, 0, 0, 0, 0xFF, 0xFF, 1] })
        {
            byte[] resto = [.. Segmento(0xDA, [1]), .. Pixeles, 0xFF, 0xD9];
            var limpio = LimpiadorDeImagenes.Limpiar([0xFF, 0xD8, .. Segmento(0xE1, [.. "Exif\0\0"u8, .. exif]), .. resto]);
            Assert.Equal([0xFF, 0xD8, .. resto], limpio);
        }
    }

    [Fact]
    public void Un_jpeg_cortado_a_la_mitad_conserva_los_pixeles_que_tiene()
    {
        byte[] resto = [.. Segmento(0xDA, [1]), .. Pixeles];

        var limpio = LimpiadorDeImagenes.Limpiar([0xFF, 0xD8, .. Segmento(0xFE, Encoding.ASCII.GetBytes(Gps)), .. resto]);

        Assert.Equal([0xFF, 0xD8, .. resto], limpio);
    }

    /// <summary>EXIF con la marca del teléfono, la orientación y la ubicación.</summary>
    private static byte[] Tiff(int orientacion, bool bigEndian)
    {
        byte[] Dos(int v) => bigEndian ? [(byte)(v >> 8), (byte)v] : [(byte)v, (byte)(v >> 8)];
        byte[] Cuatro(int v) => bigEndian ? [.. Dos(v >> 16), .. Dos(v)] : [.. Dos(v), .. Dos(v >> 16)];
        return
        [
            .. bigEndian ? "MM\0*"u8 : "II*\0"u8, .. Cuatro(8), .. Dos(3),
            .. Dos(0x010F), .. Dos(2), .. Cuatro(Gps.Length), .. Cuatro(50),
            .. Dos(0x0112), .. Dos(3), .. Cuatro(1), .. Dos(orientacion), 0, 0,
            .. Dos(0x8825), .. Dos(4), .. Cuatro(1), .. Cuatro(50),
            .. Cuatro(0), .. Encoding.ASCII.GetBytes(Gps),
        ];
    }

    private static byte[] SoloOrientacion(int orientacion) =>
        [.. "II*\0"u8, 8, 0, 0, 0, 1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, (byte)orientacion, 0, 0, 0, 0, 0, 0, 0];

    private static byte[] Segmento(byte marca, byte[] datos) =>
        [0xFF, marca, (byte)((datos.Length + 2) >> 8), (byte)(datos.Length + 2), .. datos];

    private static byte[] Trozo(string tipo, byte[] datos)
    {
        byte[] contenido = [.. Encoding.ASCII.GetBytes(tipo), .. datos];
        var crc = 0xFFFFFFFFu;
        foreach (var b in contenido)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        var largo = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(largo, datos.Length);
        var suma = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(suma, ~crc);
        return [.. largo, .. contenido, .. suma];
    }

    private static byte[] Bloque(string tipo, byte[] datos)
    {
        var largo = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(largo, datos.Length);
        byte[] relleno = datos.Length % 2 == 0 ? [] : [0];
        return [.. Encoding.ASCII.GetBytes(tipo), .. largo, .. datos, .. relleno];
    }

    private static byte[] Riff(byte[] bloques) => Bloque("RIFF", [.. "WEBP"u8, .. bloques]);
}
