using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Application.Features.Portal;

/// <summary>
/// Arma lo que ve el cliente en el portal (<see cref="PortalDto"/>). Lo comparten la consulta y la respuesta al
/// presupuesto para que las dos devuelvan exactamente lo mismo: una sola forma de armar el DTO, una sola lista de datos
/// expuestos. Reglas de orden y tope: ver <see cref="ConsultarPortalHandler"/>.
/// </summary>
internal sealed class ArmadorDelPortal(IDispositivoRepositorio dispositivos, IOrdenReparacionRepositorio ordenes)
{
    /// <summary>Arma el DTO con una consulta por tipo de dato (equipos, órdenes y presupuestos vigentes): nada de N+1.</summary>
    public async Task<PortalDto> ArmarAsync(Cliente cliente, CancellationToken ct)
    {
        var equipos = await dispositivos.ListarPorClienteAsync(cliente.Id, ct);
        var lista = await ordenes.ListarPorClienteAsync(cliente.Id, ConsultarPortalHandler.MaximoReparaciones, ct);

        var equiposPorId = equipos.ToDictionary(d => d.Id);
        var faltantes = lista.Select(o => o.DispositivoId).Distinct().Where(id => !equiposPorId.ContainsKey(id)).ToList();
        if (faltantes.Count > 0)
        {
            // No debería pasar (el equipo de una orden es del mismo cliente), pero si pasa se busca igual, en una sola consulta.
            foreach (var equipo in await dispositivos.ObtenerPorIdsAsync(faltantes, ct))
            {
                equiposPorId[equipo.Id] = equipo;
            }
        }

        // Solo versiones enviadas: un borrador del taller nunca llega al cliente.
        var vigentes = (await ordenes.ObtenerVersionesEnviadasVigentesAsync(lista.Select(o => o.Id), ct))
            .ToDictionary(v => v.OrdenId);

        var reparaciones = lista
            .Where(o => equiposPorId.ContainsKey(o.DispositivoId))
            .OrderBy(o => ConsultarPortalHandler.EstaActiva(o.Estado) ? 0 : 1)
            .ThenByDescending(o => o.CreadoEn)
            .ThenByDescending(o => o.Numero)
            .Select(o => new ReparacionPortalDto(
                o.Numero,
                o.Estado,
                ConsultarPortalHandler.EstaActiva(o.Estado),
                EquipoPortalDto.Desde(equiposPorId[o.DispositivoId]),
                o.ProblemaInformado,
                o.TiposReparacion.ToList(),
                o.OtroTipoDescripcion,
                o.FechaEstimadaEntrega,
                o.CreadoEn,
                o.EntregadoEn,
                vigentes.TryGetValue(o.Id, out var vigente) ? PresupuestoPortalDto.Desde(vigente) : null,
                o.InformeNoRealizado))
            .ToList();

        var listaDeEquipos = equipos
            .OrderBy(d => d.Marca, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Modelo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.CreadoEn)
            .ThenBy(d => d.Id)
            .Select(EquipoPortalDto.Desde)
            .ToList();

        return new PortalDto(cliente.Nombre, listaDeEquipos, reparaciones);
    }
}
