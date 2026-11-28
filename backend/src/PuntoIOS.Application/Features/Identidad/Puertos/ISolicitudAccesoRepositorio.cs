using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.Puertos;

/// <summary>
/// Puerto de persistencia de las solicitudes de acceso (cuentas de Firebase que intentaron ingresar sin estar
/// registradas). Comparte la unidad de trabajo con <see cref="IUsuarioRepositorio"/>: lo que se prepara acá se
/// aplica con el <c>GuardarCambiosAsync</c> de cualquiera de los dos.
/// </summary>
public interface ISolicitudAccesoRepositorio
{
    Task<SolicitudAcceso?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct);

    Task<SolicitudAcceso?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Cantidad total de solicitudes guardadas (para el tope que evita que se acumulen sin límite).</summary>
    Task<int> ContarAsync(CancellationToken ct);

    /// <summary>
    /// Solicitudes cuyo email todavía no pertenece a ningún usuario, de la más reciente (último intento) a la más
    /// vieja, como mucho <paramref name="maximo"/>.
    /// </summary>
    Task<IReadOnlyList<SolicitudAcceso>> ListarPendientesAsync(int maximo, CancellationToken ct);

    void Agregar(SolicitudAcceso solicitud);

    void Eliminar(SolicitudAcceso solicitud);

    /// <summary>Prepara el borrado de las solicitudes con ese email (normalizado); se aplica al guardar.</summary>
    Task EliminarPorEmailAsync(string emailNormalizado, CancellationToken ct);

    /// <summary>
    /// Guarda los cambios. Si otra solicitud en paralelo ya insertó la misma cuenta (uid duplicado), lo ignora.
    /// Ante cualquier otra falla la registra en el log, descarta los cambios pendientes de solicitudes y la propaga.
    /// </summary>
    Task GuardarCambiosAsync(CancellationToken ct);
}
