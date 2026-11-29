using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Portal.ConsultarPortal;

/// <summary>
/// Lo que ve el cliente en el portal público (SDD §7). Son records PROPIOS del portal, separados a propósito de los
/// DTO del personal (<c>OrdenReparacionDto</c>, <c>DispositivoDto</c>, <c>ClienteResumenDto</c>): así, agregar un campo
/// interno a esos DTO nunca lo publica por accidente. Ningún record del portal lleva identificadores internos (Id de
/// cliente, orden, equipo o versión), ni datos del técnico, diagnóstico, pruebas, mediciones, componentes, trabajo
/// realizado, notas internas, checklist, desbloqueo, garantía, cobro, fotos o quién creó o respondió algo.
/// <c>Nombre</c> es solo el nombre de pila: nada de apellido, teléfono, email ni dirección.
/// </summary>
public sealed record PortalDto(
    string Nombre,
    IReadOnlyList<EquipoPortalDto> Equipos,
    IReadOnlyList<ReparacionPortalDto> Reparaciones);

/// <summary>Equipo del cliente. Del IMEI o número de serie solo viajan los últimos 4 caracteres.</summary>
public sealed record EquipoPortalDto(
    string Marca,
    string Modelo,
    string? Almacenamiento,
    string? Color,
    string? ImeiUltimosDigitos)
{
    public static EquipoPortalDto Desde(Dispositivo dispositivo) =>
        new(
            dispositivo.Marca,
            dispositivo.Modelo,
            dispositivo.Almacenamiento,
            dispositivo.Color,
            UltimosDigitos(dispositivo.ImeiSerie));

    /// <summary>
    /// Últimos <see cref="Dispositivo.CaracteresVisibles"/> caracteres del IMEI normalizado. Si el valor no es más largo
    /// que eso (no debería pasar: el mínimo válido es mayor) se devuelve null, para no mostrar nunca el valor completo.
    /// </summary>
    public static string? UltimosDigitos(string? imeiSerie) =>
        imeiSerie is { Length: > Dispositivo.CaracteresVisibles } ? imeiSerie[^Dispositivo.CaracteresVisibles..] : null;
}

/// <summary>
/// Una reparación del cliente. <c>Estado</c> es el código tal cual (el frontend lo traduce). <c>Activa</c>: todavía no
/// se entregó ni se canceló. <c>IngresoEn</c>: cuándo entró el equipo al taller. <c>Presupuesto</c>: solo la versión
/// enviada vigente (nunca un borrador), o null si todavía no se le envió ninguno. <c>InformeNoRealizado</c>: el informe del
/// técnico cuando la reparación no se pudo realizar (es para el cliente, no es una nota interna); null si no hay.
/// </summary>
public sealed record ReparacionPortalDto(
    long Numero,
    string Estado,
    bool Activa,
    EquipoPortalDto Equipo,
    string ProblemaInformado,
    IReadOnlyList<string> TiposReparacion,
    string? OtroTipoDescripcion,
    DateOnly? FechaEstimadaEntrega,
    DateTimeOffset IngresoEn,
    DateTimeOffset? EntregadoEn,
    PresupuestoPortalDto? Presupuesto,
    string? InformeNoRealizado = null);

/// <summary>
/// Versión enviada vigente del presupuesto. <c>Estado</c>: "pendiente", "aprobado" o "rechazado" (ver
/// <see cref="EstadosDePresupuestoPortal"/>). No dice quién lo creó ni quién registró la respuesta.
/// </summary>
public sealed record PresupuestoPortalDto(
    int Numero,
    IReadOnlyList<ItemPresupuestoPortalDto> Items,
    decimal Total,
    string Estado,
    DateTimeOffset? RespondidoEn)
{
    public static PresupuestoPortalDto Desde(VersionDePresupuesto version) =>
        new(
            version.Numero,
            version.Items.Select(i => new ItemPresupuestoPortalDto(i.Descripcion, i.Tipo, i.Monto)).ToList(),
            version.Total,
            version.RespuestaAprobada switch
            {
                null => EstadosDePresupuestoPortal.Pendiente,
                true => EstadosDePresupuestoPortal.Aprobado,
                false => EstadosDePresupuestoPortal.Rechazado,
            },
            version.RespondidoEn);
}

/// <summary>
/// Ítem del presupuesto que ve el cliente: solo descripción, tipo y monto. La marca, la calidad y el proveedor de los
/// repuestos son datos internos del taller y no van acá.
/// </summary>
public sealed record ItemPresupuestoPortalDto(string Descripcion, string Tipo, decimal Monto);

/// <summary>Estado del presupuesto vigente tal como lo ve el cliente.</summary>
public static class EstadosDePresupuestoPortal
{
    public const string Pendiente = "pendiente";
    public const string Aprobado = "aprobado";
    public const string Rechazado = "rechazado";
}
