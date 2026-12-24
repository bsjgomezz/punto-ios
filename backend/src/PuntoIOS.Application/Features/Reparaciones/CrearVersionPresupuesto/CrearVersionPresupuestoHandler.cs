using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Proveedores;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;

/// <summary>
/// Ítem pedido. Mano de obra: solo el monto (la descripción es opcional; sin ella queda "Mano de obra") y nada de marca,
/// calidad ni proveedor. Repuesto: puede ser del stock (<c>VarianteId</c> + <c>Cantidad</c>; el servidor copia la
/// descripción y el costo promedio) o "a comprar" (descripción, marca y proveedor obligatorios). <c>CostoUnitario</c> es
/// lo que le cuesta al local: solo lo usan el personal y el cálculo del precio.
/// </summary>
public sealed record ItemPresupuestoInput(
    string? Descripcion,
    string? Tipo,
    decimal Monto,
    string? Marca = null,
    string? Calidad = null,
    Guid? ProveedorId = null,
    Guid? VarianteId = null,
    int Cantidad = 1,
    decimal? CostoUnitario = null);

/// <summary>
/// <paramref name="Enviar"/>: false = "Guardar borrador" (no lo ve el cliente ni cambia el estado); true = "Guardar y
/// enviar" (la versión se crea y se envía en el mismo paso).
/// </summary>
public sealed record CrearVersionPresupuestoCommand(Guid OrdenId, List<ItemPresupuestoInput>? Items, bool Enviar = false);

/// <summary>
/// Crea una versión nueva del presupuesto de la orden (nunca se edita una existente) y deja registro de la versión y
/// el total, anteriores y nuevos. Toda versión nace borrador; con <see cref="CrearVersionPresupuestoCommand.Enviar"/> se
/// envía en el mismo paso (ver <see cref="EnviarPresupuesto.EnvioDePresupuesto"/>): diagnosticando o aprobado →
/// esperando aprobación; esperando aprobación → queda igual (el cliente responde la nueva). Un borrador no cambia el
/// estado. Solo se presupuesta con la orden diagnosticando, esperando aprobación o aprobada
/// (<see cref="OrdenReparacion.PresupuestoEditable"/>); si no, 409 <see cref="PresupuestoNoEditable"/>.
/// <para>
/// S30a: un repuesto puede venir del stock por su variante. En ese caso la descripción (<c>Producto Variante</c>) y el
/// costo salen del servidor: el cliente del panel no los inventa. Un repuesto "a comprar" mantiene la regla de marca y
/// proveedor.
/// </para>
/// <para>
/// S30a-bis: con los ajustes bloqueados el backend recalcula el precio de los repuestos (costo × cantidad × multiplicador) y
/// exige ese valor (409 <c>monto_regulado</c>). Sin bloquear, el monto que manda el técnico se respeta; si viene en cero se
/// completa con el sugerido.
/// </para>
/// <para>
/// Mano de obra: con <c>presupuestos.mano_de_obra</c> se escribe libre, esté o no bloqueado. Sin él vale la base (en cero se completa)
/// o la que ya tenía la versión vigente, que la puso alguien que podía; otro monto, o cobrarla más veces, es 409
/// <c>monto_regulado</c> (<see cref="ManoDeObraSinPermiso"/>).
/// </para>
/// <para>
/// Costos: sin repuestos.ver_costos no se ven, así que un repuesto a comprar que llega sin costo conserva el que tenía
/// (<see cref="CostosGuardados"/>). Quien los ve y lo manda vacío, lo borra.
/// </para>
/// <para>
/// Concurrencia: la lectura (orden y versión vigente), las validaciones y la escritura corren con la orden bloqueada
/// (<see cref="IOrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>). Así se atienden de a una.
/// </para>
/// </summary>
public sealed class CrearVersionPresupuestoHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IProveedorRepositorio proveedores,
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador)
{
    public const string PresupuestoNoEditable = "presupuesto_no_editable";
    public const string MontoRegulado = "monto_regulado";
    public const string RepuestoSinCosto = "repuesto_sin_costo";

    /// <summary>Mensaje del 409 cuando la orden no está en un estado que se pueda presupuestar.</summary>
    public const string MensajeNoEditable =
        "El presupuesto solo se puede armar, enviar o eliminar mientras la orden se diagnostica, espera la aprobación o está aprobada.";

    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(CrearVersionPresupuestoCommand comando, CancellationToken ct)
    {
        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            comando.OrdenId, token => CrearConOrdenBloqueadaAsync(comando, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        // Ya confirmado, fuera del bloqueo (armar el DTO no necesita retenerlo).
        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    /// <summary>
    /// Corre con la orden bloqueada: la orden y la versión vigente se leen acá adentro (no antes), así el número de la
    /// versión nueva sale de lo último confirmado. Valida todo antes de tocar nada; si algo no da, devuelve el error sin
    /// haber agregado ni modificado nada. Si todo da, devuelve la orden ya guardada.
    /// </summary>
    private async Task<Resultado<OrdenReparacion>> CrearConOrdenBloqueadaAsync(
        CrearVersionPresupuestoCommand comando, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(comando.OrdenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (!orden.PresupuestoEditable)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.Conflicto, PresupuestoNoEditable, MensajeNoEditable);
        }

        var entradas = comando.Items ?? [];
        if (entradas.Any(i => i is null))
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Validacion, "presupuesto_invalido", "Cada ítem del presupuesto tiene que venir con sus datos.");
        }

        // Los repuestos "a comprar" siguen exigiendo marca y proveedor; los del stock toman todo del inventario.
        if (entradas.Any(i => i.Tipo == TiposDeItemPresupuesto.Repuesto
            && i.VarianteId is null
            && (string.IsNullOrWhiteSpace(i.Marca) || i.ProveedorId is null)))
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Validacion, "presupuesto_invalido", "Cada repuesto a comprar necesita la marca y el proveedor.");
        }

        // El proveedor de cada repuesto a comprar tiene que existir en el local; su nombre se copia al ítem.
        var idsDeProveedores = entradas
            .Where(i => i.Tipo == TiposDeItemPresupuesto.Repuesto && i.VarianteId is null)
            .Select(i => i.ProveedorId!.Value)
            .Distinct()
            .ToList();
        var proveedoresPorId = idsDeProveedores.Count == 0
            ? new Dictionary<Guid, Proveedor>()
            : (await proveedores.ObtenerPorIdsAsync(idsDeProveedores, ct)).ToDictionary(p => p.Id);
        if (idsDeProveedores.Any(proveedorId => !proveedoresPorId.ContainsKey(proveedorId)))
        {
            return Resultado<OrdenReparacion>.Falla(ErroresDeProveedores.ProveedorInexistente());
        }

        // Repuestos del stock: la variante tiene que existir y ser de tipo repuesto.
        var idsDeVariantes = entradas
            .Where(i => i.Tipo == TiposDeItemPresupuesto.Repuesto && i.VarianteId is not null)
            .Select(i => i.VarianteId!.Value)
            .Distinct()
            .ToList();
        var variantesPorId = idsDeVariantes.Count == 0
            ? new Dictionary<Guid, VarianteDeProducto>()
            : (await productos.ObtenerVariantesPorIdsAsync(idsDeVariantes, ct)).ToDictionary(v => v.Id);
        if (idsDeVariantes.Any(id => !variantesPorId.ContainsKey(id)))
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Validacion, "repuesto_inexistente", "Uno de los repuestos elegidos del stock ya no existe.");
        }

        var productosPorId = variantesPorId.Count == 0
            ? new Dictionary<Guid, Producto>()
            : await productos.ObtenerProductosPorIdsAsync(
                variantesPorId.Values.Select(v => v.ProductoId).Distinct(), ct);
        if (productosPorId.Values.Any(p => p.Tipo != TiposDeAccesorio.Repuesto))
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Validacion, "repuesto_invalido", "Uno de los repuestos elegidos no es un repuesto.");
        }

        var ajustes = await ordenes.ObtenerAjustesPresupuestoAsync(ct)
            ?? AjustesDePresupuesto.PorDefecto(local.LocalId);

        // La anterior es la vigente (sin contar las eliminadas); el número nuevo sigue al más alto CONTANDO las eliminadas,
        // porque un número de versión nunca se reutiliza (además, el índice único lo impide).
        var versiones = await ordenes.ListarVersionesPresupuestoAsync(orden.Id, ct);
        var anterior = VersionDePresupuesto.VigenteEntre(versiones);
        var numero = versiones.Count == 0 ? 1 : versiones.Max(v => v.Numero) + 1;

        // Quien no ve los costos los manda vacíos sin saberlo: se conservan los que ya estaban.
        var guardados = AccesoPorTipo.Tiene(usuarioActual, Permisos.RepuestosVerCostos)
            ? new Dictionary<int, decimal>()
            : new CostosGuardados(versiones).Para(entradas);

        var manoDeObraFija = AccesoPorTipo.Tiene(usuarioActual, Permisos.PresupuestosManoDeObra)
            ? null
            : new ManoDeObraSinPermiso(anterior, ajustes.ManoDeObraBase);

        var items = new List<ItemDePresupuesto>();
        for (var posicion = 0; posicion < entradas.Count; posicion++)
        {
            var entrada = entradas[posicion];
            var tipo = entrada.Tipo ?? string.Empty;
            var cantidad = entrada.Cantidad;
            var costo = entrada.CostoUnitario ?? (guardados.TryGetValue(posicion, out var guardado) ? guardado : null);
            var descripcion = entrada.Descripcion ?? string.Empty;
            var marca = entrada.Marca;
            var calidad = entrada.Calidad;
            var proveedorId = entrada.ProveedorId;
            string? proveedorNombre = null;
            var monto = entrada.Monto;
            var varianteId = entrada.VarianteId;

            if (tipo == TiposDeItemPresupuesto.Repuesto && varianteId is { } idVariante)
            {
                var variante = variantesPorId[idVariante];
                var producto = productosPorId[variante.ProductoId];
                descripcion = $"{producto.Nombre} {variante.Nombre}".Trim();
                marca = producto.Marca;
                calidad = null;
                proveedorId = null;
                costo = variante.Costo;
                var sugerido = AjustesDePresupuesto.PrecioSugerido(costo ?? 0, cantidad, ajustes.MultiplicadorRepuesto);

                if (ajustes.Bloqueado)
                {
                    if (costo is null || sugerido <= 0)
                    {
                        return SinCosto(descripcion);
                    }

                    // Sin monto (0) se completa con el regulado; otro monto distinto es 409, igual que "a comprar".
                    if (monto > 0 && monto != sugerido)
                    {
                        return MontoNoPermitido(descripcion, sugerido);
                    }

                    monto = sugerido;
                }
                else if (monto <= 0)
                {
                    if (sugerido <= 0)
                    {
                        return SinCosto(descripcion);
                    }

                    monto = sugerido;
                }
            }
            else if (tipo == TiposDeItemPresupuesto.Repuesto)
            {
                proveedorNombre = entrada.ProveedorId is { } idProveedor
                    ? proveedoresPorId[idProveedor].Nombre
                    : null;

                if (ajustes.Bloqueado)
                {
                    if (costo is null)
                    {
                        return SinCosto(descripcion);
                    }

                    var sugerido = AjustesDePresupuesto.PrecioSugerido(costo.Value, cantidad, ajustes.MultiplicadorRepuesto);
                    if (sugerido <= 0)
                    {
                        return SinCosto(descripcion);
                    }

                    // Igual que con el stock: sin monto (0) se completa, porque quien no ve costos no lo puede calcular.
                    if (monto > 0 && monto != sugerido)
                    {
                        return MontoNoPermitido(descripcion, sugerido);
                    }

                    monto = sugerido;
                }
                else if (monto <= 0 && costo is not null)
                {
                    monto = AjustesDePresupuesto.PrecioSugerido(costo.Value, cantidad, ajustes.MultiplicadorRepuesto);
                }
            }
            else if (tipo == TiposDeItemPresupuesto.ManoDeObra && manoDeObraFija is not null)
            {
                if (manoDeObraFija.Resolver(monto) is not { } fijada)
                {
                    return ManoDeObraNoPermitida(ajustes.ManoDeObraBase);
                }

                monto = fijada;
            }

            items.Add(new ItemDePresupuesto(
                descripcion,
                tipo,
                monto,
                marca,
                calidad,
                proveedorId,
                proveedorNombre,
                varianteId,
                cantidad,
                costo));
        }

        var ahora = reloj.GetUtcNow();
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;

        VersionDePresupuesto version;
        try
        {
            // Las reglas (cantidad de ítems, descripción, tipo, monto, marca, calidad, stock y costo) viven en el dominio.
            version = VersionDePresupuesto.Crear(local.LocalId, orden.Id, numero, items, usuarioId, ahora);
        }
        catch (ArgumentException ex)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.Validacion, "presupuesto_invalido", MensajeSinParametro(ex));
        }

        ordenes.AgregarVersionPresupuesto(version);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.PresupuestoCreado,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("version_presupuesto", anterior?.Numero.ToString(CultureInfo.InvariantCulture), numero.ToString(CultureInfo.InvariantCulture)),
                new CambioDeCampo("total_presupuesto", anterior is null ? null : Monto(anterior.Total), Monto(version.Total)),
            ]));

        if (comando.Enviar)
        {
            // Mismo envío que "Enviar presupuesto" sobre un borrador: libera las reservas de la versión aprobada anterior
            // (si la hay), auditoría, cambio de estado y avisos.
            await new EnviarPresupuesto.EnvioDePresupuesto(ordenes, productos, auditoria, local, notificador)
                .EnviarAsync(orden, version, usuarioId, ahora, ct);
        }

        // La versión, el envío (si lo hubo), sus registros de auditoría y los avisos se guardan juntos, dentro de la
        // transacción del bloqueo (se confirman al terminar la operación).
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }

    private static Resultado<OrdenReparacion> SinCosto(string descripcion) =>
        Resultado<OrdenReparacion>.Falla(
            TipoError.Conflicto,
            RepuestoSinCosto,
            $"El repuesto \"{descripcion}\" no tiene costo cargado: cargalo en Repuestos antes de presupuestarlo.");

    private static Resultado<OrdenReparacion> MontoNoPermitido(string descripcion, decimal esperado) =>
        Resultado<OrdenReparacion>.Falla(
            TipoError.Conflicto,
            MontoRegulado,
            $"Los montos del presupuesto están regulados: {descripcion} tiene que ser {esperado.ToString("0.00", CultureInfo.InvariantCulture)}.");

    private static Resultado<OrdenReparacion> ManoDeObraNoPermitida(decimal manoDeObraBase) =>
        Resultado<OrdenReparacion>.Falla(
            TipoError.Conflicto,
            MontoRegulado,
            $"La mano de obra la fija el Administrador: va una sola vez y es de {NotificadorDeReparaciones.Pesos(manoDeObraBase)}.");

    /// <summary>Monto para el historial, siempre con punto y dos decimales ("15000.50").</summary>
    private static string Monto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>
    /// <see cref="ArgumentException.Message"/> le agrega " (Parameter 'x')" al mensaje: se lo saca para mostrarlo
    /// a quien usa la app. Si el runtime lo arma distinto, se deja el mensaje completo.
    /// </summary>
    private static string MensajeSinParametro(ArgumentException ex)
    {
        var sufijo = $" (Parameter '{ex.ParamName}')";
        return ex.ParamName is not null && ex.Message.EndsWith(sufijo, StringComparison.Ordinal)
            ? ex.Message[..^sufijo.Length]
            : ex.Message;
    }
}
