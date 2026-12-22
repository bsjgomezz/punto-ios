namespace PuntoIOS.Application.Common.Archivos;

/// <summary>
/// Reconoce el formato real de un comprobante de pago por sus primeros bytes: las imágenes de <see cref="FormatoDeImagen"/>
/// o un PDF (no confía en el nombre ni en el tipo declarado).
/// </summary>
public static class FormatoDeComprobante
{
    public const int BytesNecesarios = FormatoDeImagen.BytesNecesarios;

    public static (string TipoContenido, string Extension)? Detectar(ReadOnlySpan<byte> cabecera) =>
        cabecera.StartsWith("%PDF-"u8) ? ("application/pdf", "pdf") : FormatoDeImagen.Detectar(cabecera);
}
