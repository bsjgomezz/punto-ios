using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.Puertos;

public interface IRolRepositorio
{
    Task<IReadOnlyList<Rol>> ListarAsync(CancellationToken ct);

    Task<Rol?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Busca un nombre ya usado, sin distinguir mayúsculas ni acentos (excluye el rol que se edita).</summary>
    Task<bool> ExisteNombreNormalizadoAsync(string nombreNormalizado, Guid? excluirId, CancellationToken ct);

    /// <summary>Cantidad de usuarios (activos o no) que tienen asignado el rol.</summary>
    Task<int> ContarUsuariosAsync(Guid rolId, CancellationToken ct);

    void Agregar(Rol rol);

    void Eliminar(Rol rol);

    /// <summary>
    /// Guarda en la misma unidad de trabajo que la auditoría. Traduce los conflictos de PostgreSQL (xmin e índice
    /// único del nombre) a excepciones de Application, para que los handlers no dependan de EF Core ni de Npgsql.
    /// </summary>
    Task GuardarCambiosAsync(CancellationToken ct);
}
