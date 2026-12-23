using System.Globalization;
using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Canjes.CrearSolicitud;

/// <summary>
/// Pedido de cotización tal como llega del formulario: los textos sin interpretar (un valor mal escrito responde su
/// código, no un 400 genérico). <c>CelularInteresId</c>: el iPhone de la tienda que le interesa (opcional).
/// <c>Captura</c>: la del historial de piezas y servicios (obligatoria salvo <c>SinHistorialDePiezas</c>). <c>Fotos</c>:
/// hasta 6.
/// </summary>
public sealed record CrearSolicitudDeCanjeCommand(
    string Uid,
    string? CelularInteresId,
    string? Modelo,
    string? Almacenamiento,
    string? PorcentajeBateria,
    string? Imei,
    bool SinHistorialDePiezas,
    string? Comentario,
    ArchivoEntrante? Captura,
    IReadOnlyList<ArchivoEntrante> Fotos);

/// <summary>
/// La cuenta de cliente ofrece su iPhone en canje (<c>POST /mi-cuenta/canjes</c>). En orden, y sin tocar el almacén
/// mientras algo no valga: 404 <c>cuenta_inexistente</c>; 400 <c>modelo_invalido</c>, <c>almacenamiento_invalido</c>,
/// <c>bateria_invalida</c>, <c>imei_invalido</c>, <c>comentario_invalido</c>, <c>captura_requerida</c>,
/// <c>demasiadas_fotos</c>, <c>imagen_muy_grande</c> / <c>formato_no_admitido</c> (con <c>campo</c>) y
/// <c>celular_no_disponible</c>. Después, en una transacción con la cuenta bloqueada <c>FOR UPDATE</c>: 409
/// <c>perfil_incompleto</c> (con <c>campos</c>) y <c>demasiadas_solicitudes</c> (3 abiertas), y 429
/// <c>demasiadas_solicitudes_hoy</c> (6 en 24 horas, contando las canceladas). Si todo está bien crea la
/// solicitud nueva, guarda las imágenes en <c>canjes/{id}/</c>, la audita (<c>creado</c>, con el IMEI enmascarado) y avisa a
/// quienes tienen <c>canjes.gestionar</c>.
/// </summary>
public sealed class CrearSolicitudDeCanjeHandler(
    ICuentaClienteRepositorio cuentas,
    ICanjeRepositorio canjes,
    ICelularRepositorio celulares,
    IAlmacenDeArchivos almacen,
    IAuditoriaRepositorio auditoria,
    NotificadorDeCanjes notificador,
    ILocalActual local,
    TimeProvider reloj)
{
    public async Task<Resultado<SolicitudDeCanjeDto>> HandleAsync(CrearSolicitudDeCanjeCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(comando.Uid, ct);
        if (cuenta is null)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        if (Validar(comando, out var datos) is { } invalido)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(invalido);
        }

        var leidas = new List<(string Tipo, ImagenLeida Imagen)>();
        try
        {
            if (comando.Captura is { } captura)
            {
                var leida = await LectorDeImagenesDeCanje.LeerAsync(captura, CanjesErrores.CampoCaptura, ct);
                if (!leida.EsExitoso)
                {
                    return Resultado<SolicitudDeCanjeDto>.Falla(leida.Error!);
                }

                leidas.Add((TiposDeImagenDeCanje.Historial, leida.Valor!));
            }

            foreach (var foto in comando.Fotos)
            {
                var leida = await LectorDeImagenesDeCanje.LeerAsync(foto, CanjesErrores.CampoFotos, ct);
                if (!leida.EsExitoso)
                {
                    return Resultado<SolicitudDeCanjeDto>.Falla(leida.Error!);
                }

                leidas.Add((TiposDeImagenDeCanje.Foto, leida.Valor!));
            }

            (Guid Id, string Nombre)? celularInteres = null;
            if (!string.IsNullOrWhiteSpace(comando.CelularInteresId))
            {
                var celular = Guid.TryParse(comando.CelularInteresId.Trim(), out var celularId)
                    ? await celulares.ObtenerPorIdAsync(celularId, ct)
                    : null;
                if (celular is null || !EstadosDeCelular.EsVisibleEnCatalogo(celular.Estado))
                {
                    return Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Celular());
                }

                celularInteres = (celular.Id, string.Join(' ', new[] { celular.Modelo, celular.Almacenamiento, celular.Color }
                    .Where(p => !string.IsNullOrWhiteSpace(p))));
            }

            var cuentaId = cuenta.Id;
            return await canjes.EjecutarEnTransaccionAsync(
                token => CrearAsync(cuentaId, datos, leidas, celularInteres, token), ct);
        }
        finally
        {
            foreach (var (_, imagen) in leidas)
            {
                await imagen.Contenido.DisposeAsync();
            }
        }
    }

    /// <summary>Valida los textos y la cantidad de imágenes, sin leer los archivos. Null si todo vale.</summary>
    private static Error? Validar(CrearSolicitudDeCanjeCommand comando, out DatosDeCanje datos)
    {
        datos = null!;
        var modelo = comando.Modelo?.Trim();
        if (ModelosDeIphone.Buscar(modelo) is null)
        {
            return CanjesErrores.Modelo();
        }

        var almacenamiento = comando.Almacenamiento?.Trim();
        if (!ModelosDeIphone.CapacidadValida(modelo, almacenamiento))
        {
            return CanjesErrores.Almacenamiento();
        }

        if (!int.TryParse(comando.PorcentajeBateria?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var bateria)
            || bateria is < 0 or > 100)
        {
            return CanjesErrores.Bateria();
        }

        if (!SolicitudDeCanje.ImeiEsValido(comando.Imei))
        {
            return CanjesErrores.Imei();
        }

        var comentario = string.IsNullOrWhiteSpace(comando.Comentario) ? null : comando.Comentario.Trim();
        if (comentario is { Length: > SolicitudDeCanje.LargoMaximoComentario })
        {
            return CanjesErrores.Comentario();
        }

        if (comando.Captura is null && !comando.SinHistorialDePiezas)
        {
            return CanjesErrores.Captura();
        }

        if (comando.Fotos.Count > SolicitudDeCanje.MaximoFotos)
        {
            return CanjesErrores.Fotos();
        }

        datos = new DatosDeCanje(modelo!, almacenamiento!, bateria, comando.Imei!, comando.SinHistorialDePiezas, comentario);
        return null;
    }

    private async Task<Resultado<SolicitudDeCanjeDto>> CrearAsync(
        Guid cuentaId,
        DatosDeCanje datos,
        IReadOnlyList<(string Tipo, ImagenLeida Imagen)> leidas,
        (Guid Id, string Nombre)? celularInteres,
        CancellationToken ct)
    {
        await canjes.BloquearCuentaAsync(cuentaId, ct);

        // Releída con la cuenta bloqueada: el perfil que se copia es el de este momento.
        var cuenta = await cuentas.ObtenerPorIdAsync(cuentaId, ct);
        if (cuenta is null)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var faltan = PedidoDeTienda.CamposFaltantesDelPerfil(cuenta);
        if (faltan.Count > 0)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Perfil(faltan));
        }

        if (await canjes.ContarAbiertasAsync(cuentaId, ct) >= SolicitudDeCanje.MaximoAbiertasPorCuenta)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Demasiadas());
        }

        var ahora = reloj.GetUtcNow();
        var recientes = await canjes.ListarCreadasDesdeAsync(cuentaId, ahora.AddDays(-1), ct);
        if (recientes.Count >= SolicitudDeCanje.MaximoPorDiaPorCuenta)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(
                CanjesErrores.DemasiadasHoy(recientes[^SolicitudDeCanje.MaximoPorDiaPorCuenta].AddDays(1) - ahora));
        }

        var numero = await canjes.ReservarNumeroAsync(ct);
        var solicitud = SolicitudDeCanje.Crear(
            local.LocalId,
            numero,
            cuenta,
            datos,
            leidas.Select(l => new ImagenNuevaDeCanje(l.Tipo, l.Imagen.Extension, l.Imagen.TipoContenido, l.Imagen.Contenido.Length))
                .ToList(),
            celularInteres,
            ahora);

        return await almacen.BorrarSiFallaAsync([.. solicitud.Imagenes.Select(i => i.Ruta)], async () =>
        {
            // Crear arma la captura primero y después las fotos en el orden recibido, igual que la lista leída.
            var historial = leidas.Where(l => l.Tipo == TiposDeImagenDeCanje.Historial);
            var fotos = leidas.Where(l => l.Tipo == TiposDeImagenDeCanje.Foto);
            foreach (var (imagen, leida) in solicitud.Imagenes.Zip(historial.Concat(fotos)))
            {
                leida.Imagen.Contenido.Position = 0;
                await almacen.GuardarAsync(imagen.Ruta, leida.Imagen.Contenido, ct);
            }

            canjes.Agregar(solicitud);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Canje,
                solicitud.Id,
                AccionesAuditadas.Creado,
                null,
                ahora,
                [
                    new CambioDeCampo("numero", null, solicitud.Numero),
                    new CambioDeCampo("cuenta_cliente", null, cuenta.Id.ToString()),
                    new CambioDeCampo("modelo", null, solicitud.Modelo),
                    new CambioDeCampo("almacenamiento", null, solicitud.Almacenamiento),
                    new CambioDeCampo("imei", null, Dispositivo.Enmascarar(solicitud.Imei)),
                    new CambioDeCampo("imagenes", null, solicitud.Imagenes.Count.ToString(CultureInfo.InvariantCulture)),
                ]));
            await notificador.SolicitudCreadaAsync(solicitud, ahora, ct);
            await canjes.GuardarCambiosAsync(ct);

            return Resultado<SolicitudDeCanjeDto>.Ok(SolicitudDeCanjeDto.Desde(solicitud, ahora));
        });
    }
}
