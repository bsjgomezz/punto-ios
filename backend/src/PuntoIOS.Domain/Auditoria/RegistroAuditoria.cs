namespace PuntoIOS.Domain.Auditoria;

/// <summary>Un campo que cambió: valor anterior y valor nuevo (null = vacío).</summary>
public sealed record CambioDeCampo(string Campo, string? Anterior, string? Nuevo);

public static class EntidadesAuditadas
{
    public const string Cliente = "cliente";
    public const string Dispositivo = "dispositivo";
    public const string Reparacion = "reparacion";

    /// <summary>Celular en venta (catálogo de celulares), con sus reservas y su venta (Fase 9).</summary>
    public const string Celular = "celular";

    /// <summary>
    /// Local: los ajustes de las reservas de celulares (Fase 9), los datos para transferir y los ajustes del presupuesto
    /// (cambios "multiplicador_repuesto", que es sensible, "mano_de_obra_base" y "bloqueado").
    /// </summary>
    public const string Local = "local";

    /// <summary>Rol del personal, con sus permisos (S23.7).</summary>
    public const string Rol = "rol";

    /// <summary>
    /// Usuario del personal: alta, cambio de rol, activación o baja y eliminación (cambios "nombre", "email" a medias, "rol" y
    /// "activo", solo los que cambiaron).
    /// </summary>
    public const string Usuario = "usuario";

    /// <summary>
    /// Cuenta de cliente: alta como personal (S23.6), cambios del perfil, la foto y el vínculo (S23.8) y el vínculo que hace
    /// el personal desde Clientes (S23.8b, con el usuario que lo hizo).
    /// </summary>
    public const string CuentaCliente = "cuenta_cliente";

    /// <summary>Producto de la tienda de accesorios (S23.9), con sus variantes, fotos y movimientos de stock.</summary>
    public const string Producto = "producto";

    /// <summary>Pedido de la tienda (S23.10): creado, preparado, entregado, cancelado o vencido.</summary>
    public const string Pedido = "pedido";

    /// <summary>
    /// Compra a un proveedor (S29b): creada (cambios "numero", "proveedor", "fecha", "comprobante", "items", "unidades" y
    /// "total") o anulada (cambios "estado" y "motivo"). Cada variante además registra su <c>stock_movido</c> en el producto.
    /// </summary>
    public const string Compra = "compra";

    /// <summary>Proveedor (S29b): creado, editado, dado de baja o de alta.</summary>
    public const string Proveedor = "proveedor";

    /// <summary>
    /// Venta de mostrador (S30b): creada (cambios "numero", "items", "unidades", "total", "metodo_pago", "cliente" y
    /// "descuento") o anulada ("estado" y "motivo"). Cada variante además registra su <c>stock_movido</c> en el producto.
    /// </summary>
    public const string VentaMostrador = "venta_mostrador";

    /// <summary>
    /// Solicitud de canje (plan canje): creada, oferta enviada, aceptada o rechazada, cerrada o cancelada. Alta y
    /// cancelación usan <see cref="AccionesAuditadas.Creado"/> y <see cref="AccionesAuditadas.Cancelado"/>.
    /// </summary>
    public const string Canje = "canje";

    /// <summary>
    /// Comentario de un cliente en la web: creado (sin usuario; cambios "canal" —cuenta o portal—, "compra" y "estrellas"),
    /// borrado por el cliente, quitado por el local o vuelto a mostrar.
    /// </summary>
    public const string Comentario = "comentario";
}

public static class AccionesAuditadas
{
    public const string Creado = "creado";
    public const string Editado = "editado";

    /// <summary>Se eliminó un rol o un usuario del personal (el alta y el cambio usan <see cref="Creado"/> y <see cref="Editado"/>).</summary>
    public const string Eliminado = "eliminado";

    /// <summary>Alguien vio el IMEI o número de serie completo de un equipo.</summary>
    public const string ImeiConsultado = "imei_consultado";

    public const string CodigoGenerado = "codigo_generado";

    /// <summary>Se generó un código nuevo y el anterior dejó de funcionar.</summary>
    public const string CodigoRegenerado = "codigo_regenerado";

    /// <summary>Alguien del personal vio o envió el código de seguimiento.</summary>
    public const string CodigoConsultado = "codigo_consultado";

    /// <summary>Alguien vio el código o patrón de desbloqueo de un equipo en reparación.</summary>
    public const string DesbloqueoConsultado = "desbloqueo_consultado";

    public const string FotoAgregada = "foto_agregada";

    /// <summary>Se quitó una foto (borrado lógico; el cambio "foto" guarda el id de la foto quitada).</summary>
    public const string FotoEliminada = "foto_eliminada";

    /// <summary>Se reordenaron las fotos (el cambio "orden" guarda los ids de las fotos, antes y después, separados por coma).</summary>
    public const string FotosReordenadas = "fotos_reordenadas";

    /// <summary>La orden pasó de un estado a otro (el cambio guarda el anterior y el nuevo).</summary>
    public const string EstadoCambiado = "estado_cambiado";

    /// <summary>Se creó una versión nueva del presupuesto (el cambio guarda versión y total, anteriores y nuevos).</summary>
    public const string PresupuestoCreado = "presupuesto_creado";

    /// <summary>
    /// Se envió al cliente una versión del presupuesto que era borrador (el cambio "version_presupuesto" guarda el número
    /// en "nuevo"). Desde ahí el cliente la ve en el portal y la puede responder.
    /// </summary>
    public const string PresupuestoEnviado = "presupuesto_enviado";

    /// <summary>Se registró la respuesta (aprobado o rechazado) a la versión vigente del presupuesto.</summary>
    public const string PresupuestoRespondido = "presupuesto_respondido";

    /// <summary>
    /// Se eliminó (borrado lógico) la versión vigente del presupuesto. El cambio "version_presupuesto" guarda la versión
    /// eliminada (anterior) y la que quedó vigente (nuevo; vacío si no queda ninguna).
    /// </summary>
    public const string PresupuestoEliminado = "presupuesto_eliminado";

    /// <summary>Se registró la entrega del equipo: garantía elegida, monto cobrado y método de pago.</summary>
    public const string EntregaRegistrada = "entrega_registrada";

    /// <summary>
    /// Se deshizo la entrega de una reparación o de un pedido ya cobrados. Cambios: "estado" (entregado → el anterior), "motivo",
    /// "monto_devuelto" y, en un pedido, "estado_de_pago" si cambió. No es un <see cref="EstadoCambiado"/>: los tiempos del taller se
    /// miden con esos.
    /// </summary>
    public const string EntregaDeshecha = "entrega_deshecha";

    /// <summary>Cambió el costo de compra de un celular en venta (cambio "costo_compra"; sensible: solo con ver_costos).</summary>
    public const string CostoCompraCambiado = "costo_compra_cambiado";

    /// <summary>Se agregó un gasto de reacondicionamiento (cambios "concepto" y "monto" nuevos; sensible).</summary>
    public const string GastoAgregado = "gasto_agregado";

    /// <summary>Se quitó (borró) un gasto de reacondicionamiento (cambios "concepto" y "monto" anteriores; sensible).</summary>
    public const string GastoEliminado = "gasto_eliminado";

    /// <summary>
    /// Cambió cómo se pagó un equipo o uno de sus arreglos (cambios "arreglo" —su concepto, solo si es de uno—, "forma_de_pago" y
    /// "monto_pagado"; sensible).
    /// </summary>
    public const string PagoDeCostoCambiado = "pago_de_costo_cambiado";

    /// <summary>
    /// Se completó el costo de una venta de celular que no lo tenía (cambios "costo_total" y "ganancia" nuevos; sensible).
    /// </summary>
    public const string GananciaRecalculada = "ganancia_recalculada";

    /// <summary>La persona guardó su perfil de cliente (los cambios llevan solo los campos que cambiaron).</summary>
    public const string PerfilEditado = "perfil_editado";

    /// <summary>La persona subió o reemplazó la foto de su perfil de cliente.</summary>
    public const string FotoCambiada = "foto_cambiada";

    /// <summary>La persona quitó la foto de su perfil de cliente.</summary>
    public const string FotoQuitada = "foto_quitada";

    /// <summary>La cuenta de cliente se vinculó con una ficha de cliente (el cambio "cliente" guarda el id de la ficha).</summary>
    public const string Vinculada = "vinculada";

    /// <summary>La cuenta de cliente dejó de estar vinculada (el cambio "cliente" guarda el id de la ficha anterior).</summary>
    public const string Desvinculada = "desvinculada";

    /// <summary>
    /// Se anuló la ficha de cliente por duplicada (S23.8b), o una compra a un proveedor (S29b, cambios "estado" y "motivo").
    /// En la ficha de cliente, cambios: "reemplazada_por" (id de la ficha nueva),
    /// "equipos_movidos" y "reparaciones_movidas" (cantidades) y, si tenía, "codigo_seguimiento" y "cuenta_web" (email).
    /// </summary>
    public const string Anulada = "anulada";

    /// <summary>
    /// La ficha nueva recibió lo de la ficha que se anuló al crearla (S23.8b). Cambios: "anulada" (id de la ficha anulada),
    /// "equipos_recibidos" y "reparaciones_recibidas" (cantidades) y, si había, "codigo_seguimiento" y "cuenta_web" (email).
    /// </summary>
    public const string ReemplazaAnulada = "reemplaza_anulada";

    /// <summary>El personal vinculó la ficha con una cuenta web (el cambio "cuenta_web" guarda el email de la cuenta).</summary>
    public const string CuentaWebVinculada = "cuenta_web_vinculada";

    /// <summary>El personal desvinculó la ficha de su cuenta web (el cambio "cuenta_web" guarda el email anterior).</summary>
    public const string CuentaWebDesvinculada = "cuenta_web_desvinculada";

    /// <summary>Se agregó una variante a un producto (S23.9). Cambios: "variante" (id) y sus datos iniciales.</summary>
    public const string VarianteAgregada = "variante_agregada";

    /// <summary>Se editó una variante (S23.9). Cambios: "variante" (id) y los campos que cambiaron.</summary>
    public const string VarianteEditada = "variante_editada";

    /// <summary>
    /// Se registró un movimiento de stock (S23.9). Cambios: "variante" (id), "movimiento" (tipo), "cantidad" y "stock"
    /// (anterior y nuevo).
    /// </summary>
    public const string StockMovido = "stock_movido";

    /// <summary>El local separó el pedido de la tienda (S23.10). Cambio: "estado" (pendiente → preparado).</summary>
    public const string Preparado = "preparado";

    /// <summary>Se entregó el pedido y se registraron las ventas (S23.10). Cambio: "estado" (anterior → entregado).</summary>
    public const string Entregado = "entregado";

    /// <summary>
    /// Se canceló el pedido y se liberó la reserva (S23.10). Cambios: "estado", "cancelado_por" (cliente o local) y
    /// "motivo".
    /// </summary>
    public const string Cancelado = "cancelado";

    /// <summary>
    /// El vigilante canceló un pedido pendiente cuya reserva venció (S23.10). Cambios: "estado", "cancelado_por"
    /// (vencimiento) y "motivo".
    /// </summary>
    public const string Vencido = "vencido";

    /// <summary>
    /// Se reservó el celular (Fase 9). Cambios: "reserva" (id), "cliente" (id), "precio_acordado", "monto_sena",
    /// "metodo_pago_sena", "vence_en" y "estado" (disponible → reservado).
    /// </summary>
    public const string Reservado = "reservado";

    /// <summary>Se cambió el vencimiento de la reserva activa. Cambios: "reserva" (id) y "vence_en" (anterior y nuevo).</summary>
    public const string ReservaExtendida = "reserva_extendida";

    /// <summary>
    /// El personal canceló la reserva. Cambios: "reserva" (id), "motivo", "monto_sena", "destino_sena" (pendiente →
    /// por_decidir) y "estado" (reservado → disponible).
    /// </summary>
    public const string ReservaCancelada = "reserva_cancelada";

    /// <summary>
    /// El vigilante venció la reserva (sin usuario). Cambios: "reserva" (id), "monto_sena", "destino_sena" (pendiente →
    /// por_decidir) y, si el celular seguía reservado, "estado" (reservado → disponible).
    /// </summary>
    public const string ReservaVencida = "reserva_vencida";

    /// <summary>Se devolvió la seña de una reserva vencida o cancelada. Cambios: "reserva" (id), "monto_sena" y "destino_sena".</summary>
    public const string SenaDevuelta = "sena_devuelta";

    /// <summary>Se retuvo la seña de una reserva vencida o cancelada. Cambios: "reserva" (id), "monto_sena" y "destino_sena".</summary>
    public const string SenaRetenida = "sena_retenida";

    /// <summary>
    /// Se vendió el celular (Fase 9). Cambios: "venta" (id), "cliente" (id o vacío), "reserva" (id, si venía de una),
    /// "precio_final", "sena_aplicada", "saldo", "metodo_pago_saldo", "garantia" y "estado" (anterior → vendido). Sin
    /// costos (son sensibles).
    /// </summary>
    public const string Vendido = "vendido";

    /// <summary>
    /// Se anuló la venta que lo había vendido: es una venta caída. Cambios: "venta" (id), "venta_mostrador" o "pedido" (número, si
    /// salió de ahí), "motivo" y "estado" (vendido → oculto, o → reservado si vuelve a su pedido o a su reserva).
    /// </summary>
    public const string VentaAnulada = "venta_anulada";

    /// <summary>Se dio de baja un proveedor (S29b, baja lógica). Cambio: "activo" (si → no).</summary>
    public const string DadoDeBaja = "dado_de_baja";

    /// <summary>Se volvió a dar de alta un proveedor dado de baja (S29b). Cambio: "activo" (no → si).</summary>
    public const string DadoDeAlta = "dado_de_alta";

    /// <summary>El local mandó una oferta de canje. Cambios: "oferta" (número), "monto", "plazo_hasta" y "estado".</summary>
    public const string OfertaEnviada = "oferta_enviada";

    /// <summary>El cliente aceptó la oferta de canje. Cambios: "oferta" (número) y "estado" (cotizada → aceptada).</summary>
    public const string OfertaAceptada = "oferta_aceptada";

    /// <summary>El cliente rechazó la oferta de canje. Cambios: "oferta" (número) y "estado" (cotizada → rechazada).</summary>
    public const string OfertaRechazada = "oferta_rechazada";

    /// <summary>El local cerró la solicitud de canje. Cambios: "estado" (anterior → cerrada), "motivo" y "nota".</summary>
    public const string Cerrado = "cerrado";

    /// <summary>El cliente subió el comprobante de la transferencia de un pedido.</summary>
    public const string PagoInformado = "pago_informado";

    /// <summary>El local aceptó el comprobante: el pedido quedó pagado por transferencia.</summary>
    public const string PagoConfirmado = "pago_confirmado";

    /// <summary>El local rechazó el comprobante de un pedido, con motivo.</summary>
    public const string ComprobanteRechazado = "comprobante_rechazado";

    /// <summary>
    /// El vigilante (sin usuario) le recordó al local que revise el comprobante de un pedido. Es de ahí que se cuenta el plazo para
    /// volver a vender el iPhone.
    /// </summary>
    public const string ComprobanteRecordado = "comprobante_recordado";

    /// <summary>
    /// El vigilante (sin usuario) volvió a poner en venta los iPhones de un pedido porque nadie revisó el comprobante. Cambio:
    /// "celulares_liberados" (cuántos). El pedido sigue pendiente. En cada celular queda como <see cref="ReservaVencida"/>.
    /// </summary>
    public const string CelularesLiberados = "celulares_liberados";

    /// <summary>El local registró a mano el pago de un pedido, sin comprobante.</summary>
    public const string PagoRegistrado = "pago_registrado";

    /// <summary>El local devolvió el dinero de un pedido pagado que canceló.</summary>
    public const string DevolucionRegistrada = "devolucion_registrada";

    /// <summary>El cliente borró su propio comentario de la web.</summary>
    public const string BorradoPorElCliente = "borrado_por_el_cliente";

    /// <summary>El local quitó de la web el comentario de un cliente.</summary>
    public const string ComentarioQuitado = "comentario_quitado";

    /// <summary>El local volvió a mostrar un comentario que había quitado.</summary>
    public const string ComentarioMostrado = "comentario_mostrado";

    /// <summary>
    /// Se completó un testeo del equipo (orden, canje o celular). Cambios: "anda", "falla" y "sin_probar" (nombres de las
    /// pruebas; solo los que tienen alguna). El usuario es quien lo inició.
    /// </summary>
    public const string TesteoCompletado = "testeo_completado";
}

/// <summary>
/// Registro inmutable de quién hizo qué y cuándo sobre una entidad. Se guarda en la misma transacción
/// que el cambio auditado, así nunca hay cambios sin registro.
/// </summary>
public sealed class RegistroAuditoria
{
    private RegistroAuditoria()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public string Entidad { get; private set; } = string.Empty;

    public Guid EntidadId { get; private set; }

    public string Accion { get; private set; } = string.Empty;

    public Guid? UsuarioId { get; private set; }

    public DateTimeOffset Fecha { get; private set; }

    public List<CambioDeCampo> Cambios { get; private set; } = [];

    public static RegistroAuditoria Registrar(
        Guid localId,
        string entidad,
        Guid entidadId,
        string accion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        IEnumerable<CambioDeCampo>? cambios = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Entidad = entidad,
            EntidadId = entidadId,
            Accion = accion,
            UsuarioId = usuarioId,
            Fecha = fecha,
            Cambios = cambios?.ToList() ?? [],
        };
}
