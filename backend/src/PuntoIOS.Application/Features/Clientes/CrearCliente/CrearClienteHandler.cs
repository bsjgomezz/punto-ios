using System.Globalization;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.CuentasWeb;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Clientes.CrearCliente;

/// <summary>Equipo que trae el cliente al darlo de alta (opcional).</summary>
public sealed record EquipoNuevo(
    string? Marca,
    string? Modelo,
    string? Almacenamiento,
    string? Color,
    string? ImeiSerie);

/// <summary>
/// <c>CuentaWebId</c>: vincula la ficha nueva con esa cuenta web (S23.8b). <c>AnularClienteId</c>: anula esa ficha y pasa
/// sus equipos, reparaciones, código de seguimiento y cuenta web a la nueva (exige <c>clientes.anular</c>).
/// </summary>
public sealed record CrearClienteCommand(
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Email,
    string? Direccion,
    string? Observaciones,
    bool PermitirDuplicado,
    EquipoNuevo? Equipo = null,
    Guid? CuentaWebId = null,
    Guid? AnularClienteId = null);

/// <summary>
/// Registra un cliente y, si viene, el equipo que trae, en una sola operación: o se guardan los dos o ninguno.
/// Un teléfono repetido responde conflicto con las coincidencias, salvo que se confirme (p. ej. familiares) o que se
/// anule la ficha repetida. Un IMEI repetido no se permite.
/// <para>
/// S23.8b. Con <c>CuentaWebId</c> la ficha nueva queda vinculada con esa cuenta web (404 <c>cuenta_inexistente</c> si no
/// existe o es del personal; 409 <c>cuenta_ya_vinculada</c> si ya tiene ficha). Con <c>AnularClienteId</c> (403 sin
/// <c>clientes.anular</c>), en una transacción con las dos fichas y las cuentas bloqueadas: se crea la ficha nueva, se le
/// pasan los equipos y las órdenes de la anterior, su código de seguimiento (misma huella, cifrado y fecha) y su cuenta web;
/// la anterior queda anulada y reemplazada por la nueva. 404 si la anterior no existe, 409 <c>ficha_anulada</c> si ya
/// estaba anulada y 409 <c>ficha_vinculada_a_otra_cuenta</c> si estaba vinculada con una cuenta distinta de
/// <c>CuentaWebId</c>. Todo queda auditado en las dos fichas (con las cantidades movidas) y en la cuenta.
/// </para>
/// </summary>
public sealed class CrearClienteHandler(
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IOrdenReparacionRepositorio ordenes,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ClienteDto>> HandleAsync(CrearClienteCommand comando, CancellationToken ct)
    {
        var error = ClienteValidacion.Validar(
            comando.Nombre, comando.Apellido, comando.Telefono, comando.Email, comando.Direccion, comando.Observaciones);
        if (error is null && comando.Equipo is { } e)
        {
            error = DispositivoValidacion.Validar(e.Marca, e.Modelo, e.Almacenamiento, e.Color, e.ImeiSerie, null);
        }

        if (error is not null)
        {
            return Resultado<ClienteDto>.Falla(error);
        }

        var usuario = usuarioActual.GetCurrentUser();
        if (comando.AnularClienteId is not null && usuario?.Permisos?.Contains(Permisos.ClientesAnular) != true)
        {
            return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorSinPermisoParaAnular);
        }

        // Anular la ficha repetida es la otra forma de resolver el teléfono duplicado: no se vuelve a avisar.
        if (!comando.PermitirDuplicado && comando.AnularClienteId is null)
        {
            var coincidencias = await clientes.BuscarPorTelefonoAsync(Cliente.NormalizarTelefono(comando.Telefono), ct);
            if (coincidencias.Count > 0)
            {
                return Resultado<ClienteDto>.Falla(ClienteValidacion.TelefonoDuplicado(
                    await FichasDeClientes.ResumenesAsync(coincidencias, clientes, cuentas, ct)));
            }
        }

        var imei = Dispositivo.NormalizarImei(comando.Equipo?.ImeiSerie);
        if (imei is not null && await dispositivos.ObtenerPorImeiAsync(imei, ct) is { } existente)
        {
            return Resultado<ClienteDto>.Falla(
                DispositivoValidacion.ImeiDuplicado(await clientes.ObtenerPorIdAsync(existente.ClienteId, ct)));
        }

        var usuarioId = usuario?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var fichas = comando.AnularClienteId is { } anularId ? new[] { anularId } : Array.Empty<Guid>();
        var cuentasWeb = comando.CuentaWebId is { } cuentaWebId ? new[] { cuentaWebId } : Array.Empty<Guid>();

        try
        {
            // Todo lo que se lee de aquí en adelante se lee con las filas bloqueadas (la operación limpia lo leído antes).
            return await clientes.EjecutarConFichasBloqueadasAsync(
                fichas,
                cuentasWeb,
                token => CrearAsync(comando, usuarioId, ahora, token),
                ct);
        }
        catch (ConflictoDeClienteVinculadoException)
        {
            // Otra solicitud vinculó la ficha con una cuenta entre la verificación y el guardado (índice único).
            return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorClienteYaVinculado);
        }
    }

    /// <summary>
    /// Dentro de la transacción. Todas las verificaciones van antes del primer guardado: si algo falla después, la excepción
    /// descarta la transacción completa.
    /// </summary>
    private async Task<Resultado<ClienteDto>> CrearAsync(
        CrearClienteCommand comando, Guid? usuarioId, DateTimeOffset ahora, CancellationToken ct)
    {
        Cliente? anterior = null;
        CuentaCliente? cuentaDeLaAnterior = null;
        if (comando.AnularClienteId is { } anularId)
        {
            anterior = await clientes.ObtenerPorIdAsync(anularId, ct);
            if (anterior is null)
            {
                return Resultado<ClienteDto>.Falla(ClienteValidacion.ClienteInexistente);
            }

            if (anterior.EstaAnulada)
            {
                return Resultado<ClienteDto>.Falla(ClienteValidacion.FichaAnulada);
            }

            cuentaDeLaAnterior = await cuentas.ObtenerPorClienteIdAsync(anterior.Id, ct);
        }

        CuentaCliente? cuentaWeb = null;
        if (comando.CuentaWebId is { } cuentaWebId)
        {
            cuentaWeb = await cuentas.ObtenerCuentaWebAsync(cuentaWebId, ct);
            if (cuentaWeb is null)
            {
                return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorCuentaInexistente);
            }

            if (cuentaDeLaAnterior is not null && cuentaDeLaAnterior.Id != cuentaWeb.Id)
            {
                return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorFichaVinculadaAOtraCuenta);
            }

            if (cuentaWeb.ClienteId is { } vinculadaCon && vinculadaCon != anterior?.Id)
            {
                return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorCuentaYaVinculada);
            }
        }

        var cliente = Cliente.Registrar(
            local.LocalId,
            comando.Nombre!,
            comando.Apellido!,
            comando.Telefono!,
            comando.Email,
            comando.Direccion,
            comando.Observaciones,
            usuarioId,
            ahora);

        clientes.Agregar(cliente);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Cliente, cliente.Id, AccionesAuditadas.Creado, usuarioId, ahora));

        if (comando.Equipo is { } equipo)
        {
            var dispositivo = Dispositivo.Registrar(
                local.LocalId,
                cliente.Id,
                equipo.Marca!,
                equipo.Modelo!,
                equipo.Almacenamiento,
                equipo.Color,
                equipo.ImeiSerie,
                null,
                usuarioId,
                ahora);
            dispositivos.Agregar(dispositivo);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId, EntidadesAuditadas.Dispositivo, dispositivo.Id, AccionesAuditadas.Creado, usuarioId, ahora));
        }

        if (anterior is null)
        {
            if (cuentaWeb is null)
            {
                // Clientes, equipos y auditoría comparten la misma unidad de trabajo: un único guardado.
                await clientes.GuardarCambiosAsync(ct);
            }
            else
            {
                CuentasWebDeClientes.Vincular(cuentaWeb, cliente, true, auditoria, local, usuarioId, ahora);

                // Guarda todo junto; el repositorio de cuentas traduce la violación del índice único del vínculo.
                await cuentas.GuardarCambiosAsync(ct);
            }

            return Resultado<ClienteDto>.Ok(await FichasDeClientes.ArmarAsync(cliente, clientes, cuentas, ct));
        }

        await AnularAsync(anterior, cliente, cuentaDeLaAnterior ?? cuentaWeb, usuarioId, ahora, ct);
        return Resultado<ClienteDto>.Ok(await FichasDeClientes.ArmarAsync(cliente, clientes, cuentas, ct));
    }

    /// <summary>Pasa todo de <paramref name="anterior"/> a <paramref name="nueva"/>, anula la anterior y audita.</summary>
    private async Task AnularAsync(
        Cliente anterior, Cliente nueva, CuentaCliente? cuenta, Guid? usuarioId, DateTimeOffset ahora, CancellationToken ct)
    {
        // 1. La ficha nueva (y su equipo, si trajo) tiene que estar en la base antes de pasarle equipos y órdenes.
        await clientes.GuardarCambiosAsync(ct);

        // 2. Equipos y órdenes, directo en la base.
        var equipos = await dispositivos.ReasignarClienteAsync(anterior.Id, nueva.Id, ct);
        var reparaciones = await ordenes.ReasignarClienteAsync(anterior.Id, nueva.Id, ct);

        // 3. Código de seguimiento: primero se guarda la anterior sin código (la huella es única), después la nueva con él.
        var codigo = anterior.CederCodigoSeguimiento();
        if (codigo is not null)
        {
            await clientes.GuardarCambiosAsync(ct);
            nueva.RecibirCodigoSeguimiento(codigo);
        }

        // 4. Cuenta web: la de la anterior (o la de la que se crea la ficha) queda vinculada con la nueva.
        var cuentaEraDeLaAnterior = cuenta is not null && cuenta.ClienteId == anterior.Id;
        if (cuenta is not null)
        {
            CuentasWebDeClientes.Vincular(cuenta, nueva, false, auditoria, local, usuarioId, ahora);
        }

        // 5. La anterior queda anulada y reemplazada por la nueva.
        anterior.Anular(nueva.Id, usuarioId, ahora);

        var cantidadEquipos = equipos.ToString(CultureInfo.InvariantCulture);
        var cantidadReparaciones = reparaciones.ToString(CultureInfo.InvariantCulture);
        var cambiosAnterior = new List<CambioDeCampo>
        {
            new("reemplazada_por", null, nueva.Id.ToString()),
            new("equipos_movidos", null, cantidadEquipos),
            new("reparaciones_movidas", null, cantidadReparaciones),
        };
        var cambiosNueva = new List<CambioDeCampo>
        {
            new("anulada", null, anterior.Id.ToString()),
            new("equipos_recibidos", null, cantidadEquipos),
            new("reparaciones_recibidas", null, cantidadReparaciones),
        };

        if (codigo is not null)
        {
            // Nunca el código en claro: solo que se movió.
            cambiosAnterior.Add(new CambioDeCampo("codigo_seguimiento", "vigente", null));
            cambiosNueva.Add(new CambioDeCampo("codigo_seguimiento", null, "recibido de la ficha anulada"));
        }

        if (cuenta is not null)
        {
            if (cuentaEraDeLaAnterior)
            {
                cambiosAnterior.Add(new CambioDeCampo("cuenta_web", cuenta.Email, null));
            }

            cambiosNueva.Add(new CambioDeCampo("cuenta_web", null, cuenta.Email));
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Cliente, anterior.Id, AccionesAuditadas.Anulada, usuarioId, ahora, cambiosAnterior));
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Cliente,
            nueva.Id,
            AccionesAuditadas.ReemplazaAnulada,
            usuarioId,
            ahora,
            cambiosNueva));

        // Guarda la anulación, el código en la nueva, la cuenta y la auditoría; el repositorio de cuentas traduce la
        // violación del índice único del vínculo.
        await cuentas.GuardarCambiosAsync(ct);
    }
}
