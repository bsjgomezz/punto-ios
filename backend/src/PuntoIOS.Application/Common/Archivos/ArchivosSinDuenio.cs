namespace PuntoIOS.Application.Common.Archivos;

/// <summary>Evita que quede guardado un archivo que ningún registro nombra.</summary>
public static class ArchivosSinDuenio
{
    /// <summary>
    /// Ejecuta <paramref name="guardar"/> (que guarda los archivos <paramref name="rutas"/> y después sus registros en la base).
    /// Si falla, borra los archivos y deja pasar el error original. Va adentro de la transacción de quien llama, si hay una: lo
    /// que falló ahí seguro no se confirmó, así nunca se borra el archivo de un registro que sí quedó.
    /// </summary>
    public static async Task<T> BorrarSiFallaAsync<T>(
        this IAlmacenDeArchivos almacen, IReadOnlyCollection<string> rutas, Func<Task<T>> guardar)
    {
        try
        {
            return await guardar();
        }
        catch
        {
            foreach (var ruta in rutas)
            {
                try
                {
                    // Sin el token de la solicitud: si se canceló, igual hay que limpiar.
                    await almacen.EliminarAsync(ruta, CancellationToken.None);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Queda un archivo suelto; lo que importa es el error original.
                }
            }

            throw;
        }
    }
}
