using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Portal;

/// <summary>
/// Arma lo que ve el cliente en el portal (<see cref="PortalDto"/>). Lo comparten la consulta y la respuesta al
/// presupuesto para que las dos devuelvan exactamente lo mismo: una sola forma de armar el DTO, una sola lista de datos
/// expuestos. Reglas de orden y tope: ver <see cref="ConsultarPortalHandler"/>.
/// </summary>
internal sealed class ArmadorDelPortal(
    IDispositivoRepositorio dispositivos, IOrdenReparacionRepositorio ordenes, TimeProvider reloj)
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

        // Un solo instante para todas las reparaciones de la respuesta: el vencimiento no depende de cuándo se arma cada una.
        var ahora = reloj.GetUtcNow();
        var reparaciones = lista
            .Where(o => equiposPorId.ContainsKey(o.DispositivoId))
            .OrderBy(o => ConsultarPortalHandler.EstaActiva(o.Estado) ? 0 : 1)
            .ThenByDescending(o => o.CreadoEn)
            .ThenByDescending(o => o.Numero)
            .Select(o =>
            {
                var presupuesto = vigentes.TryGetValue(o.Id, out var vigente) ? PresupuestoPortalDto.Desde(vigente) : null;
                var motivo = MotivoDeDevolucion(o, presupuesto);
                var hasta = o.PlazoRetiroDesde?.AddDays(PlazoDeRetiro.Dias);
                return new ReparacionPortalDto(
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
                    presupuesto,
                    hasta,
                    hasta is not null && ahora >= hasta,
                    motivo,
                    motivo == MotivosDeDevolucionDelPortal.SinSolucion ? o.InformeNoRealizado : null);
            })
            .ToList();

        var listaDeEquipos = equipos
            .OrderBy(d => d.Marca, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Modelo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.CreadoEn)
            .ThenBy(d => d.Id)
            .Select(EquipoPortalDto.Desde)
            .ToList();

        return new PortalDto(cliente.Nombre, cliente.Apellido, listaDeEquipos, reparaciones);
    }

    /// <summary>
    /// Solo en "devolución sin reparar": el informe del técnico marca "sin solución"; si no hay informe, el rechazo del
    /// presupuesto vigente marca "rechazado por cliente". Una devolución vieja sin ninguna de las dos señales (p. ej. una
    /// migrada desde "irreparable" sin informe) no inventa un motivo: el portal muestra solo el aviso genérico.
    /// </summary>
    private static string? MotivoDeDevolucion(OrdenReparacion orden, PresupuestoPortalDto? presupuesto)
    {
        if (orden.Estado != EstadosDeReparacion.DevolucionSinReparar)
        {
            return null;
        }

        if (orden.InformeNoRealizado is not null)
        {
            return MotivosDeDevolucionDelPortal.SinSolucion;
        }

        return presupuesto?.Estado == EstadosDePresupuestoPortal.Rechazado
            ? MotivosDeDevolucionDelPortal.RechazadoPorCliente
            : null;
    }
}
