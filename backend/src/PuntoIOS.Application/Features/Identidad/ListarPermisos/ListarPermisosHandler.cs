using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.ListarPermisos;

public sealed record PermisoDto(string Codigo, string Descripcion, string Grupo);

public sealed record GrupoPermisosDto(string Nombre, IReadOnlyList<PermisoDto> Permisos);

/// <summary>Catálogo de permisos agrupado y ordenado para mostrarlo con casillas en la pantalla de roles.</summary>
public sealed class ListarPermisosHandler
{
    public IReadOnlyList<GrupoPermisosDto> Handle() =>
        Permisos.OrdenDeGrupos
            .Select(grupo => new GrupoPermisosDto(
                grupo,
                Permisos.Catalogo
                    .Where(p => Permisos.Grupos.GetValueOrDefault(p.Key) == grupo)
                    .OrderBy(p => p.Key, StringComparer.Ordinal)
                    .Select(p => new PermisoDto(p.Key, p.Value, grupo))
                    .ToList()))
            .ToList();
}
