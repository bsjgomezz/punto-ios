using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.SolicitarReparacionWeb;

/// <summary>
/// Pedido público de reparación (S23.4). <c>SitioWeb</c> es el campo trampa invisible y <c>AbiertoHaceMs</c> cuánto tardó
/// la persona en completar el formulario: los dos viajan para detectar bots. <c>Ip</c> solo se usa para la bitácora.
/// </summary>
public sealed record SolicitarReparacionWebCommand(
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Marca,
    string? Modelo,
    string? Problema,
    string? SitioWeb,
    long? AbiertoHaceMs,
    string? Ip);

/// <summary>Única respuesta del pedido web: el número de orden. Nunca el código de seguimiento ni datos del cliente.</summary>
public sealed record PedidoWebDto(long NumeroOrden);

/// <summary>
/// Crea una orden "a la espera de recibir" desde el formulario público, sin cuenta. Reutiliza el cliente con ese
/// teléfono SIN modificar sus datos o lo crea nuevo, crea un equipo sin IMEI, guarda lo que escribió la persona en la
/// orden y avisa a Recepción y a la administración. Todo en una transacción.
/// </summary>
public sealed class SolicitarReparacionWebHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IAuditoriaRepositorio auditoria,
    NotificadorDeReparaciones notificador,
    IBitacoraDePedidosWeb bitacora,
    ILocalActual local,
    TimeProvider reloj)
{
    /// <summary>Cuánto tiempo mínimo lleva completar el formulario para considerar que lo hizo una persona.</summary>
    public const long TiempoMinimoMs = 3000;

    /// <summary>Cantidad máxima de órdenes pendientes por teléfono antes de pedir que escriban por WhatsApp.</summary>
    public const int MaximoPendientesPorTelefono = 2;

    /// <summary>Marcas por defecto si el formulario no trae ninguna.</summary>
    public const string MarcaPorDefecto = "Apple";

    public async Task<Resultado<PedidoWebDto>> HandleAsync(
        SolicitarReparacionWebCommand comando, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var ip = string.IsNullOrWhiteSpace(comando.Ip) ? "desconocida" : comando.Ip.Trim();

        // Anti-spam: la respuesta es IGUAL a un pedido aceptado (202 con número de orden), pero no se guarda nada.
        // Al bot no le sirve saber que lo detectamos; a la bitácora solo llegan la IP y el motivo.
        if (!string.IsNullOrWhiteSpace(comando.SitioWeb))
        {
            bitacora.PedidoDescartado(ip, MotivoDeDescarteWeb.SitioWeb);
            return Resultado<PedidoWebDto>.Ok(new PedidoWebDto(await ordenes.ReservarNumeroOrdenAsync(ct)));
        }

        if (comando.AbiertoHaceMs is null || comando.AbiertoHaceMs < TiempoMinimoMs)
        {
            bitacora.PedidoDescartado(ip, MotivoDeDescarteWeb.MuyRapido);
            return Resultado<PedidoWebDto>.Ok(new PedidoWebDto(await ordenes.ReservarNumeroOrdenAsync(ct)));
        }

        var error = Validar(comando);
        if (error is not null)
        {
            return Resultado<PedidoWebDto>.Falla(error);
        }

        var nombre = comando.Nombre!.Trim();
        var apellido = comando.Apellido!.Trim();
        var telefono = comando.Telefono!.Trim();
        var marca = string.IsNullOrWhiteSpace(comando.Marca) ? MarcaPorDefecto : comando.Marca.Trim();
        var modelo = comando.Modelo!.Trim();
        var problema = comando.Problema!.Trim();
        var telefonoNormalizado = Cliente.NormalizarTelefono(telefono);

        var coincidencias = await clientes.BuscarPorTelefonoAsync(telefonoNormalizado, ct);
        if (await ordenes.ContarPendientesDeRecepcionAsync(coincidencias.Select(c => c.Id), ct) >= MaximoPendientesPorTelefono)
        {
            return Resultado<PedidoWebDto>.Falla(
                TipoError.Conflicto,
                "pedido_pendiente",
                "Ya tenemos pedidos tuyos pendientes. Escribinos por WhatsApp.");
        }

        // El cliente existente se reutiliza SIN tocarlo: los datos del formulario quedan en la orden (SolicitudWeb)
        // para que Recepción pueda ver si informaron otro nombre para el mismo teléfono.
        var cliente = coincidencias.FirstOrDefault();
        var clienteNuevo = cliente is null;
        if (clienteNuevo)
        {
            cliente = Cliente.Registrar(local.LocalId, nombre, apellido, telefono, null, null, null, null, ahora);
            clientes.Agregar(cliente);
        }

        var equipo = Dispositivo.Registrar(
            local.LocalId, cliente!.Id, marca, modelo, null, null, null, null, null, ahora);
        dispositivos.Agregar(equipo);

        var solicitud = SolicitudWeb.Crear(nombre, apellido, telefono, marca, modelo, ahora);
        var orden = OrdenReparacion.PendienteDeRecepcion(
            local.LocalId, cliente.Id, equipo.Id, problema, ahora, solicitud);
        ordenes.Agregar(orden);

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Reparacion, orden.Id, AccionesAuditadas.Creado, null, ahora,
            [new CambioDeCampo("canal", null, "web")]));
        if (clienteNuevo)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId, EntidadesAuditadas.Cliente, cliente.Id, AccionesAuditadas.Creado, null, ahora));
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Dispositivo, equipo.Id, AccionesAuditadas.Creado, null, ahora));

        var numero = await ordenes.EjecutarEnTransaccionAsync(
            async token =>
            {
                await ordenes.GuardarCambiosAsync(token);
                if (await notificador.PedidoWebAsync(orden, ahora, token))
                {
                    await ordenes.GuardarCambiosAsync(token);
                }

                return orden.Numero;
            },
            ct);

        return Resultado<PedidoWebDto>.Ok(new PedidoWebDto(numero));
    }

    private static Error? Validar(SolicitarReparacionWebCommand c)
    {
        if (string.IsNullOrWhiteSpace(c.Nombre) || c.Nombre.Trim().Length is < 1 or > 60)
        {
            return Invalido("nombre_invalido", "El nombre va de 1 a 60 caracteres.");
        }

        if (string.IsNullOrWhiteSpace(c.Apellido) || c.Apellido.Trim().Length is > 60)
        {
            return Invalido("apellido_invalido", "El apellido va de 1 a 60 caracteres.");
        }

        var digitos = Cliente.ContarDigitos(c.Telefono);
        if (digitos is < 8 or > Cliente.MaximoDigitosTelefono
            || Cliente.NormalizarTelefono(c.Telefono).Length < 8)
        {
            return Invalido("telefono_invalido", "Escribí un teléfono de WhatsApp válido (al menos 8 dígitos).");
        }

        var marca = string.IsNullOrWhiteSpace(c.Marca) ? MarcaPorDefecto : c.Marca.Trim();
        if (marca.Length > Dispositivo.LargoMaximoMarca)
        {
            return Invalido("marca_invalida", $"La marca admite hasta {Dispositivo.LargoMaximoMarca} caracteres.");
        }

        var modelo = c.Modelo?.Trim() ?? string.Empty;
        if (modelo.Length is < 2 or > 60)
        {
            return Invalido("modelo_invalido", "El modelo va de 2 a 60 caracteres (por ejemplo, iPhone 13 Pro).");
        }

        var problema = c.Problema?.Trim() ?? string.Empty;
        if (problema.Length is < 10 or > 1000)
        {
            return Invalido("problema_invalido", "Contanos qué le pasa con 10 a 1000 caracteres.");
        }

        return null;
    }

    private static Error Invalido(string codigo, string mensaje) =>
        new(TipoError.Validacion, codigo, mensaje);
}
