using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones;

/// <summary>
/// Orden completa para el personal. El desbloqueo nunca viaja acá: solo si existe y de qué tipo es.
/// No hay "estados disponibles": cada cambio de estado es una acción con su endpoint y su permiso (SDD §6); el frontend
/// muestra los botones según el estado y los permisos del usuario.
/// Es la vista interna del taller: incluye <c>NotasInternas</c>, que son privadas. Un futuro DTO público para el
/// cliente (portal de seguimiento, S18) NO debe reutilizar este record ni copiar <c>NotasInternas</c>.
/// <c>PresupuestoVigente</c>: la versión de presupuesto de número más alto entre las no eliminadas (puede ser un borrador:
/// ver <c>EnviadaEn</c>), o null si todavía no se
/// presupuestó (o se eliminaron todas).
/// Garantía y cobro (<c>GarantiaCodigo</c> a <c>EntregadoEn</c>): se graban al entregar; null hasta entonces.
/// <c>InformeNoRealizado</c>: el informe de "No realizarlo" (lo ve también el cliente). <c>PlazoRetiroDesde</c>: desde
/// cuándo corre el plazo de retiro de 30 días (listo para retirar o devolución sin reparar); null en otro estado.
/// </summary>
public sealed record OrdenReparacionDto(
    Guid Id,
    long Numero,
    string Estado,
    ClienteResumenDto Cliente,
    DispositivoDto Equipo,
    string ProblemaInformado,
    IReadOnlyList<string> TiposReparacion,
    string? OtroTipoDescripcion,
    UsuarioResumen? Tecnico,
    DateOnly? FechaEstimadaEntrega,
    string? DesbloqueoTipo,
    string? CreadoPor,
    DateTimeOffset CreadoEn,
    ChecklistDto Checklist,
    bool NoEnciende,
    string? Pruebas,
    string? Diagnostico,
    string? Mediciones,
    IReadOnlyList<string> ComponentesAfectados,
    string? TrabajoRealizado,
    string? NotasInternas,
    string? GarantiaCodigo,
    int? GarantiaDias,
    DateOnly? GarantiaVenceEn,
    decimal? MontoCobrado,
    string? MetodoPago,
    DateTimeOffset? EntregadoEn,
    VersionDePresupuestoDto? PresupuestoVigente,
    string? InformeNoRealizado,
    DateTimeOffset? PlazoRetiroDesde,
    DateTimeOffset? PlazoRetiroHasta,
    bool PlazoVencido,
    SolicitudWebDto? SolicitudWeb);

/// <summary>Datos del pedido web para el personal (S23.4). NUNCA se copian al DTO público del portal.</summary>
public sealed record SolicitudWebDto(
    string Nombre,
    string Apellido,
    string Telefono,
    string Marca,
    string Modelo,
    DateTimeOffset CreadaEn)
{
    public static SolicitudWebDto Desde(SolicitudWeb solicitud) =>
        new(solicitud.Nombre, solicitud.Apellido, solicitud.Telefono, solicitud.Marca, solicitud.Modelo, solicitud.CreadaEn);
}

/// <summary>Checklist de ingreso. <c>Items</c>: código → resultado (solo los revisados).</summary>
public sealed record ChecklistDto(IReadOnlyDictionary<string, bool> Items, int? SaludBateria, string? Notas);

public sealed record FotoDto(Guid Id, DateTimeOffset CreadoEn);

/// <summary>
/// Ítem del presupuesto para el personal. <c>Marca</c>, <c>Calidad</c>, <c>ProveedorId</c> y <c>ProveedorNombre</c>
/// (copia del nombre al crear la versión) son solo de los repuestos, y null en las versiones creadas antes de que
/// existieran. Son datos internos del taller: el portal del cliente usa su propio record sin ellos.
/// </summary>
public sealed record ItemPresupuestoDto(
    string Descripcion,
    string Tipo,
    decimal Monto,
    string? Marca,
    string? Calidad,
    Guid? ProveedorId,
    string? ProveedorNombre)
{
    public static ItemPresupuestoDto Desde(ItemDePresupuesto item) =>
        new(item.Descripcion, item.Tipo, item.Monto, item.Marca, item.Calidad, item.ProveedorId, item.ProveedorNombre);
}

/// <summary>
/// Una versión del presupuesto de una orden. <c>CreadoPor</c>: nombre de quien la creó.
/// <c>RespuestaAprobada</c>: true = aprobada, false = rechazada, null = sin respuesta todavía.
/// <c>RespondidoPor</c>: nombre de quien del staff registró la respuesta.
/// <c>RespondidoDesdePortal</c>: la respondió el propio cliente desde el portal público (hay respuesta pero ningún
/// usuario del personal la registró), para que el taller lo vea como "respondido por el cliente desde el portal".
/// <c>EliminadaEn</c> y <c>EliminadaPor</c>: cuándo y quién la eliminó (null si no está eliminada). Las eliminadas solo
/// aparecen en el listado de versiones del personal; nunca son la vigente ni llegan al portal del cliente.
/// <c>EnviadaEn</c> y <c>EnviadaPor</c>: cuándo y quién la envió al cliente; null = borrador (el cliente no lo ve).
/// </summary>
public sealed record VersionDePresupuestoDto(
    Guid Id,
    int Numero,
    IReadOnlyList<ItemPresupuestoDto> Items,
    decimal Total,
    string? CreadoPor,
    DateTimeOffset CreadoEn,
    bool? RespuestaAprobada,
    DateTimeOffset? RespondidoEn,
    string? RespondidoPor,
    bool RespondidoDesdePortal,
    DateTimeOffset? EliminadaEn,
    string? EliminadaPor,
    DateTimeOffset? EnviadaEn,
    string? EnviadaPor)
{
    public static VersionDePresupuestoDto Desde(VersionDePresupuesto version, IReadOnlyDictionary<Guid, string> nombres) =>
        new(
            version.Id,
            version.Numero,
            version.Items.Select(ItemPresupuestoDto.Desde).ToList(),
            version.Total,
            version.CreadoPorUsuarioId is { } c ? nombres.GetValueOrDefault(c) : null,
            version.CreadoEn,
            version.RespuestaAprobada,
            version.RespondidoEn,
            version.RespondidoPorUsuarioId is { } r ? nombres.GetValueOrDefault(r) : null,
            version.RespuestaAprobada is not null && version.RespondidoPorUsuarioId is null,
            version.EliminadaEn,
            version.EliminadaPorUsuarioId is { } e ? nombres.GetValueOrDefault(e) : null,
            version.EnviadaEn,
            version.EnviadaPorUsuarioId is { } en ? nombres.GetValueOrDefault(en) : null);

    /// <summary>
    /// Usuarios cuyos nombres hacen falta para armar el DTO de esta versión (quién la creó, quién la envió, quién registró
    /// la respuesta y quién la eliminó).
    /// </summary>
    public static IEnumerable<Guid?> UsuariosDe(VersionDePresupuesto version) =>
        [version.CreadoPorUsuarioId, version.EnviadaPorUsuarioId, version.RespondidoPorUsuarioId, version.EliminadaPorUsuarioId];
}

/// <summary>Fila de los listados de órdenes.</summary>
public sealed record OrdenResumenDto(
    Guid Id,
    long Numero,
    string Estado,
    Guid ClienteId,
    string Cliente,
    string Equipo,
    string? Tecnico,
    DateOnly? FechaEstimadaEntrega,
    DateTimeOffset CreadoEn,
    bool EsPedidoWeb,
    DateTimeOffset? PlazoRetiroHasta,
    bool PlazoVencido);

/// <summary>
/// Arma los DTO buscando en una sola consulta por tipo los clientes, equipos, presupuestos vigentes y usuarios involucrados.
/// </summary>
internal sealed class ArmadorDeOrdenes(
    IOrdenReparacionRepositorio repositorioDeOrdenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IDirectorioDeUsuarios directorio,
    TimeProvider? reloj = null)
{
    public async Task<IReadOnlyList<OrdenReparacionDto>> CompletasAsync(IReadOnlyList<OrdenReparacion> ordenes, CancellationToken ct)
    {
        var ahora = Reloj().GetUtcNow();
        var vigentes = (await repositorioDeOrdenes.ObtenerVersionesVigentesPresupuestoAsync(ordenes.Select(o => o.Id), ct))
            .ToDictionary(v => v.OrdenId);
        var (porCliente, porEquipo, nombres) = await BuscarAsync(ordenes, vigentes.Values.SelectMany(v => VersionDePresupuestoDto.UsuariosDe(v)), ct);
        return ordenes
            .Select(o => new OrdenReparacionDto(
                o.Id,
                o.Numero,
                o.Estado,
                ClienteResumenDto.Desde(porCliente[o.ClienteId]),
                DispositivoDto.Desde(porEquipo[o.DispositivoId]),
                o.ProblemaInformado,
                o.TiposReparacion,
                o.OtroTipoDescripcion,
                o.TecnicoUsuarioId is { } t ? new UsuarioResumen(t, nombres.GetValueOrDefault(t, "Usuario")) : null,
                o.FechaEstimadaEntrega,
                o.DesbloqueoTipo,
                o.CreadoPorUsuarioId is { } c ? nombres.GetValueOrDefault(c) : null,
                o.CreadoEn,
                new ChecklistDto(o.ChecklistItems.ToDictionary(i => i.Codigo, i => i.Valor), o.SaludBateria, o.NotasChecklist),
                o.NoEnciende,
                o.Pruebas,
                o.Diagnostico,
                o.Mediciones,
                o.ComponentesAfectados,
                o.TrabajoRealizado,
                o.NotasInternas, // Solo para el personal: no pasar NotasInternas a un DTO público (S18).
                o.GarantiaCodigo,
                o.GarantiaDias,
                o.GarantiaVenceEn,
                o.MontoCobrado,
                o.MetodoPago,
                o.EntregadoEn,
                vigentes.TryGetValue(o.Id, out var vigente) ? VersionDePresupuestoDto.Desde(vigente, nombres) : null,
                o.InformeNoRealizado,
                o.PlazoRetiroDesde,
                o.PlazoRetiroDesde is { } desde ? PlazoDeRetiro.Hasta(desde) : null,
                PlazoDeRetiro.Vencido(o.PlazoRetiroDesde, ahora),
                o.SolicitudWeb is { } solicitud ? SolicitudWebDto.Desde(solicitud) : null))
            .ToList();
    }

    public async Task<IReadOnlyList<OrdenResumenDto>> ResumenesAsync(IReadOnlyList<OrdenReparacion> ordenes, CancellationToken ct)
    {
        var ahora = Reloj().GetUtcNow();
        var (porCliente, porEquipo, nombres) = await BuscarAsync(ordenes, [], ct);
        return ordenes
            .Select(o =>
            {
                var cliente = porCliente[o.ClienteId];
                var equipo = porEquipo[o.DispositivoId];
                return new OrdenResumenDto(
                    o.Id,
                    o.Numero,
                    o.Estado,
                    cliente.Id,
                    $"{cliente.Apellido}, {cliente.Nombre}",
                    $"{equipo.Marca} {equipo.Modelo}",
                    o.TecnicoUsuarioId is { } t ? nombres.GetValueOrDefault(t) : null,
                    o.FechaEstimadaEntrega,
                    o.CreadoEn,
                    o.SolicitudWeb is not null,
                    o.PlazoRetiroDesde is { } desde ? PlazoDeRetiro.Hasta(desde) : null,
                    PlazoDeRetiro.Vencido(o.PlazoRetiroDesde, ahora));
            })
            .ToList();
    }

    private TimeProvider Reloj() => reloj ?? TimeProvider.System;

    private async Task<(Dictionary<Guid, Domain.Clientes.Cliente>, Dictionary<Guid, Domain.Clientes.Dispositivo>, IReadOnlyDictionary<Guid, string>)>
        BuscarAsync(IReadOnlyList<OrdenReparacion> ordenes, IEnumerable<Guid?> otrosUsuarios, CancellationToken ct)
    {
        var porCliente = (await clientes.ObtenerPorIdsAsync(ordenes.Select(o => o.ClienteId).Distinct(), ct))
            .ToDictionary(c => c.Id);
        var porEquipo = (await dispositivos.ObtenerPorIdsAsync(ordenes.Select(o => o.DispositivoId).Distinct(), ct))
            .ToDictionary(d => d.Id);
        var usuarios = ordenes
            .SelectMany(o => new[] { o.TecnicoUsuarioId, o.CreadoPorUsuarioId })
            .Concat(otrosUsuarios)
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct();
        var nombres = await directorio.ObtenerNombresAsync(usuarios, ct);
        return (porCliente, porEquipo, nombres);
    }
}
