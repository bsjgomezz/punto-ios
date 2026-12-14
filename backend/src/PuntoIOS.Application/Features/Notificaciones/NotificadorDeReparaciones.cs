using System.Globalization;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Notificaciones;

/// <summary>
/// Arma los avisos internos que generan las acciones sobre una orden de reparación y los agrega al repositorio de
/// notificaciones. NO guarda: el handler que lo llama lo hace ANTES de su <c>GuardarCambiosAsync</c>, así los avisos se
/// confirman en la misma transacción que la acción (si la acción falla o se rechaza, no queda ningún aviso).
/// <para>
/// Reglas de destinatarios: nunca se avisa a quien hizo la acción (<c>actorId</c>; en el portal no hay), solo a usuarios
/// activos, y cada usuario recibe a lo sumo UN aviso por acción aunque cumpla más de una condición (p. ej. un
/// administrador que además es el técnico asignado). "Recepción" son los usuarios cuyo rol tiene
/// <see cref="PermisoRecepcion"/> (hoy Administrador, Admin2, Gestión y Recepción/Ventas; el Técnico no).
/// Los títulos de los cambios de estado cuentan qué pasó con las palabras del flujo simplificado (SDD §6), p. ej.
/// "Orden 7: reparación terminada, lista para retirar".
/// </para>
/// <para>
/// Los datos del cliente y del equipo para los textos se leen con una consulta por tipo, y solo si hay a quién avisar.
/// </para>
/// </summary>
public sealed class NotificadorDeReparaciones(
    INotificacionRepositorio notificaciones,
    IDestinatariosDeNotificaciones destinatarios,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos)
{
    /// <summary>Permiso que identifica a "Recepción y Administración": quienes reciben y entregan los equipos y cobran.</summary>
    public const string PermisoRecepcion = Permisos.ReparacionesRecepcion;

    /// <summary>Hasta cuántos caracteres del problema informado se copian en el aviso de equipo recibido.</summary>
    public const int LargoMaximoProblemaEnTexto = 200;

    /// <summary>
    /// Formato de pesos argentinos armado a mano (punto de miles, coma decimal, dos decimales): no depende de que el
    /// servidor tenga los datos de cultura "es-AR" instalados, y da lo mismo que muestra el frontend ("$ 15.000,50").
    /// </summary>
    private static readonly NumberFormatInfo FormatoPesos = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberGroupSizes = [3],
        NegativeSign = "-",
    };

    /// <summary>Ruta del frontend con el detalle de la orden.</summary>
    public static string Enlace(Guid ordenId) => $"/reparaciones/{ordenId}";

    /// <summary>"$ 15.000,50".</summary>
    public static string Pesos(decimal monto) => "$ " + monto.ToString("N2", FormatoPesos);

    /// <summary>
    /// Evento "equipo recibido": al técnico asignado, si hay uno, está activo y no es quien recibió el equipo. Devuelve
    /// true si agregó algún aviso (así quien llama sabe si tiene algo más para guardar).
    /// </summary>
    public async Task<bool> EquipoRecibidoAsync(
        OrdenReparacion orden, Cliente cliente, Dispositivo equipo, Guid? actorId, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = await DestinatariosAsync(orden.TecnicoUsuarioId, incluirRecepcion: false, actorId, ct);
        if (ids.Count == 0)
        {
            return false;
        }

        var problema = Notificacion.Recortar(orden.ProblemaInformado, LargoMaximoProblemaEnTexto);
        Agregar(
            orden,
            ids,
            TiposDeNotificacion.EquipoRecibido,
            $"Orden {Numero(orden)}: te asignaron un equipo",
            $"{NombreEquipo(equipo)} de {NombreCliente(cliente)}. Problema informado: \"{problema}\"",
            ahora);
        return true;
    }

    /// <summary>
    /// Pedido de reparación desde la web (S23.4): avisa a Recepción y a quienes pueden cancelar órdenes (roles de
    /// administración), una sola vez por persona. El texto usa lo que escribió quien hizo el pedido, no el nombre del
    /// cliente que se haya reutilizado. No hay actor: viene de una persona sin cuenta.
    /// </summary>
    public async Task<bool> PedidoWebAsync(OrdenReparacion orden, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = await DestinatariosConPermisosAsync(
            [PermisoRecepcion, Permisos.ReparacionesCancelar], actorId: null, ct);
        if (ids.Count == 0)
        {
            return false;
        }

        var solicitud = orden.SolicitudWeb!;
        Agregar(
            orden,
            ids,
            TiposDeNotificacion.PedidoWeb,
            "Nuevo pedido de reparación desde la web",
            $"Nuevo pedido de reparación desde la web: {solicitud.Modelo} de {solicitud.Nombre} {solicitud.Apellido}",
            ahora);
        return true;
    }

    /// <summary>
    /// Plazos de retiro vencidos (S23.5): un aviso por orden a Recepción y a los roles de administración, deduplicados.
    /// El caso de uso ya se encarga de reclamar cada orden una sola vez; acá solo se arman los avisos.
    /// </summary>
    public async Task PlazosVencidosAsync(
        IReadOnlyList<OrdenReparacion> ordenes, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = await DestinatariosConPermisosAsync(
            [PermisoRecepcion, Permisos.ReparacionesCancelar], actorId: null, ct);
        if (ids.Count == 0)
        {
            return;
        }

        foreach (var orden in ordenes)
        {
            var cliente = await clientes.ObtenerPorIdAsync(orden.ClienteId, ct);
            var equipo = await dispositivos.ObtenerPorIdAsync(orden.DispositivoId, ct);
            Agregar(
                orden,
                ids,
                TiposDeNotificacion.PlazoVencido,
                $"Venció el plazo de retiro de la orden N° {Numero(orden)} ({equipo?.Modelo ?? "Equipo"} de {NombreCliente(cliente)})",
                $"La orden N° {Numero(orden)} superó los {PlazoDeRetiro.Dias} días sin retirar. Coordiná con el cliente.",
                ahora);
        }
    }

    /// <summary>
    /// Repuestos del presupuesto que no se pudieron reservar por falta de stock (S30a): un aviso a quienes gestionan las
    /// compras (<c>compras.gestionar</c>). No hay actor: la aprobación la puede haber hecho el cliente desde el portal.
    /// </summary>
    public async Task<bool> RepuestoFaltanteAsync(
        OrdenReparacion orden, IReadOnlyList<string> faltantes, DateTimeOffset ahora, CancellationToken ct)
    {
        if (faltantes.Count == 0)
        {
            return false;
        }

        var ids = await DestinatariosConPermisosAsync([Permisos.ComprasGestionar], actorId: null, ct);
        if (ids.Count == 0)
        {
            return false;
        }

        var detalle = string.Join("; ", faltantes);
        Agregar(
            orden,
            ids,
            TiposDeNotificacion.RepuestoFaltante,
            $"Orden {Numero(orden)}: falta stock de repuestos",
            Notificacion.Recortar(
                $"Al aprobar el presupuesto no alcanzaba el stock de: {detalle}. Cargá la compra o ajustá el stock antes de terminar la reparación.",
                Notificacion.LargoMaximoTexto),
            ahora);
        return true;
    }

    /// <summary>
    /// Evento "respuesta del cliente desde el portal" (solo cuando la respuesta se aplicó): al técnico asignado y a
    /// Recepción. No hay actor (respondió el cliente). Reemplaza al aviso de cambio de estado: no se manda también ese.
    /// </summary>
    public async Task PresupuestoRespondidoPorPortalAsync(
        OrdenReparacion orden, VersionDePresupuesto version, bool aprobado, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = await DestinatariosAsync(orden.TecnicoUsuarioId, incluirRecepcion: true, actorId: null, ct);
        if (ids.Count == 0)
        {
            return;
        }

        var (equipo, cliente) = await DatosAsync(orden, ct);
        Agregar(
            orden,
            ids,
            TiposDeNotificacion.PresupuestoRespondidoPortal,
            $"Orden {Numero(orden)}: el cliente {(aprobado ? "aprobó" : "rechazó")} el presupuesto",
            TextoPresupuesto(equipo, cliente, version),
            ahora);
    }

    /// <summary>
    /// Evento "presupuesto enviado al cliente" (un borrador no avisa a nadie): a Recepción (menos quien lo envió), para que
    /// sepan que el cliente tiene algo para responder. Si además la orden cambió de estado (<paramref name="estadoAnterior"/>
    /// es el de ANTES de la acción), el técnico asignado recibe UN aviso de cambio de estado, salvo que ya reciba el del
    /// presupuesto.
    /// </summary>
    public async Task PresupuestoEnviadoAsync(
        OrdenReparacion orden,
        VersionDePresupuesto version,
        string estadoAnterior,
        Guid? actorId,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var recepcion = await DestinatariosAsync(null, incluirRecepcion: true, actorId, ct);
        List<Guid> tecnico = orden.Estado == estadoAnterior
            ? []
            : (await DestinatariosAsync(orden.TecnicoUsuarioId, incluirRecepcion: false, actorId, ct))
                .Where(id => !recepcion.Contains(id))
                .ToList();
        if (recepcion.Count == 0 && tecnico.Count == 0)
        {
            return;
        }

        var (equipo, cliente) = await DatosAsync(orden, ct);
        if (recepcion.Count > 0)
        {
            Agregar(
                orden,
                recepcion,
                TiposDeNotificacion.PresupuestoCreado,
                $"Orden {Numero(orden)}: presupuesto enviado al cliente",
                TextoPresupuesto(equipo, cliente, version),
                ahora);
        }

        if (tecnico.Count > 0)
        {
            AgregarCambioDeEstado(orden, tecnico, estadoAnterior, equipo, cliente, ahora);
        }
    }

    /// <summary>
    /// Evento "cambio de estado": al técnico asignado y, si el estado final es "listo para retirar" o "devolución sin
    /// reparar" (Recepción tiene que entregar el equipo), también a Recepción. <paramref name="estadoAnterior"/> es el de ANTES de la acción: una acción, un aviso por destinatario.
    /// Si el estado no cambió no hace nada.
    /// </summary>
    public async Task EstadoCambiadoAsync(
        OrdenReparacion orden, string estadoAnterior, Guid? actorId, DateTimeOffset ahora, CancellationToken ct)
    {
        if (orden.Estado == estadoAnterior)
        {
            return;
        }

        var avisarRecepcion = EstadosDeReparacion.ConPlazoDeRetiro.Contains(orden.Estado);
        var ids = await DestinatariosAsync(orden.TecnicoUsuarioId, avisarRecepcion, actorId, ct);
        if (ids.Count == 0)
        {
            return;
        }

        var (equipo, cliente) = await DatosAsync(orden, ct);
        AgregarCambioDeEstado(orden, ids, estadoAnterior, equipo, cliente, ahora);
    }

    /// <summary>
    /// Técnico asignado (si está activo) y, si se pide, Recepción; sin el actor y sin repetidos. El técnico va primero.
    /// Si el técnico ya figura entre los de Recepción no se lo vuelve a consultar (ya se sabe que está activo).
    /// </summary>
    private async Task<List<Guid>> DestinatariosAsync(
        Guid? tecnicoId, bool incluirRecepcion, Guid? actorId, CancellationToken ct)
    {
        var recepcion = incluirRecepcion
            ? await destinatarios.UsuariosConPermisoAsync(PermisoRecepcion, ct)
            : Array.Empty<Guid>();

        var resultado = new List<Guid>();
        if (tecnicoId is { } tecnico && tecnico != actorId
            && (recepcion.Contains(tecnico) || (await destinatarios.SoloActivosAsync([tecnico], ct)).Contains(tecnico)))
        {
            resultado.Add(tecnico);
        }

        foreach (var id in recepcion)
        {
            if (id != actorId && !resultado.Contains(id))
            {
                resultado.Add(id);
            }
        }

        return resultado;
    }

    /// <summary>Usuarios activos con cualquiera de los permisos indicados, sin repetidos ni el actor.</summary>
    private async Task<List<Guid>> DestinatariosConPermisosAsync(
        IReadOnlyList<string> permisos, Guid? actorId, CancellationToken ct)
    {
        var ids = new List<Guid>();
        foreach (var permiso in permisos)
        {
            ids.AddRange(await destinatarios.UsuariosConPermisoAsync(permiso, ct));
        }

        return ids.Where(id => id != actorId).Distinct().ToList();
    }

    private async Task<(string Equipo, string Cliente)> DatosAsync(OrdenReparacion orden, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(orden.ClienteId, ct);
        var equipo = await dispositivos.ObtenerPorIdAsync(orden.DispositivoId, ct);
        return (NombreEquipo(equipo), NombreCliente(cliente));
    }

    private void AgregarCambioDeEstado(
        OrdenReparacion orden, IEnumerable<Guid> ids, string estadoAnterior, string equipo, string cliente, DateTimeOffset ahora) =>
        Agregar(
            orden,
            ids,
            TiposDeNotificacion.EstadoCambiado,
            $"Orden {Numero(orden)}: {QuePaso(orden.Estado)}",
            $"{equipo} de {cliente}. Pasó de \"{NombreEstado(estadoAnterior)}\" a \"{NombreEstado(orden.Estado)}\".",
            ahora);

    private void Agregar(
        OrdenReparacion orden, IEnumerable<Guid> ids, string tipo, string titulo, string texto, DateTimeOffset ahora)
    {
        foreach (var id in ids)
        {
            notificaciones.Agregar(
                Notificacion.Crear(orden.LocalId, id, tipo, titulo, texto, Enlace(orden.Id), orden.Id, ahora));
        }
    }

    private static string TextoPresupuesto(string equipo, string cliente, VersionDePresupuesto version) =>
        $"{equipo} de {cliente}. Versión {version.Numero.ToString(CultureInfo.InvariantCulture)}, total {Pesos(version.Total)}.";

    private static string Numero(OrdenReparacion orden) => orden.Numero.ToString(CultureInfo.InvariantCulture);

    private static string NombreEstado(string estado) => EstadosDeReparacion.Nombre(estado);

    /// <summary>Qué pasó con la orden al llegar a <paramref name="estado"/>, para el título del aviso.</summary>
    public static string QuePaso(string estado) => estado switch
    {
        EstadosDeReparacion.Recibido => "el equipo llegó al local",
        EstadosDeReparacion.Diagnosticando => "empezó el diagnóstico",
        EstadosDeReparacion.EsperandoAprobacion => "presupuesto enviado, esperando la respuesta del cliente",
        EstadosDeReparacion.Aprobado => "presupuesto aprobado, a reparar",
        EstadosDeReparacion.ListoParaRetirar => "reparación terminada, lista para retirar",
        EstadosDeReparacion.DevolucionSinReparar => "devolución sin reparar, lista para retirar",
        EstadosDeReparacion.Entregado => "equipo entregado",
        EstadosDeReparacion.Cancelado => "orden cancelada",
        _ => NombreEstado(estado),
    };

    /// <summary>"Apple iPhone 13". Si el equipo no se encontrara (no debería pasar), "Equipo".</summary>
    private static string NombreEquipo(Dispositivo? equipo) =>
        equipo is null ? "Equipo" : $"{equipo.Marca} {equipo.Modelo}".Trim();

    /// <summary>"Ana Pérez". Si el cliente no se encontrara (no debería pasar), "cliente sin datos".</summary>
    private static string NombreCliente(Cliente? cliente) =>
        cliente is null ? "cliente sin datos" : $"{cliente.Nombre} {cliente.Apellido}".Trim();
}
