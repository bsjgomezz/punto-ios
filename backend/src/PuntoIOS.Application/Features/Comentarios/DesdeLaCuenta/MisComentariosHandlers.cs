using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Comentarios.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Comentarios;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.Comentarios.DesdeLaCuenta;

/// <summary>
/// La persona detrás de una cuenta: sus pedidos web y, si vinculó su ficha, las reparaciones y ventas a su nombre. El nombre
/// que se publica es el de la cuenta; si no tiene uno usable, el de la ficha.
/// </summary>
public sealed class ComentaristaDeLaCuenta(IClienteRepositorio clientes, IComentarioRepositorio comentarios)
{
    internal async Task<Comentarista> ArmarAsync(CuentaCliente cuenta, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cuenta);
        var ficha = cuenta.ClienteId is { } clienteId ? await clientes.ObtenerPorIdAsync(clienteId, ct) : null;
        var fichas = ficha is null ? [] : await comentarios.FichasDeLaPersonaAsync(ficha.Id, ct);
        return new Comentarista(
            new DuenoDeCompras(cuenta.Id, fichas, SoloReparaciones: false),
            ficha?.Id,
            NombrePublico.PrimeroUsable((cuenta.Nombre, cuenta.Apellido), (ficha?.Nombre, ficha?.Apellido)),
            ComentariosDeLaPersona.CanalCuenta);
    }
}

/// <summary><c>GET /mi-cuenta/comentarios</c>: lo que puede comentar y lo que ya comentó.</summary>
public sealed class ConsultarMisComentariosHandler(
    ICuentaClienteRepositorio cuentas, ComentaristaDeLaCuenta comentarista, ComentariosDeLaPersona comentarios)
{
    public async Task<Resultado<MisComentariosDto>> HandleAsync(string uid, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        return cuenta is null
            ? Resultado<MisComentariosDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente)
            : Resultado<MisComentariosDto>.Ok(await comentarios.ConsultarAsync(await comentarista.ArmarAsync(cuenta, ct), ct));
    }
}

/// <summary>Todo como llega: lo que falta o no vale lo rechaza el caso de uso con su código.</summary>
public sealed record ComentarDesdeCuentaCommand(string Uid, string? Tipo, string? Id, decimal? Estrellas, string? Texto);

/// <summary><c>POST /mi-cuenta/comentarios</c>. Errores: ver <see cref="ErroresDeComentario"/>.</summary>
public sealed class ComentarDesdeCuentaHandler(
    ICuentaClienteRepositorio cuentas, ComentaristaDeLaCuenta comentarista, ComentariosDeLaPersona comentarios)
{
    public async Task<Resultado<MiComentarioDto>> HandleAsync(ComentarDesdeCuentaCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(comando.Uid, ct);
        if (cuenta is null)
        {
            return Resultado<MiComentarioDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var revisado = ComentariosDeLaPersona.Revisar(comando.Estrellas, comando.Texto);
        return revisado.EsExitoso
            ? await comentarios.ComentarAsync(
                await comentarista.ArmarAsync(cuenta, ct), comando.Tipo, comando.Id, revisado.Valor!, ct)
            : Resultado<MiComentarioDto>.Falla(revisado.Error!);
    }
}

/// <summary>
/// <c>DELETE /mi-cuenta/comentarios/{id}</c>: borra uno de los que ve en "hechos" (los que hizo con su cuenta, aunque después
/// haya desvinculado la ficha, y los de las compras de su ficha). El que quitó el local no se puede borrar: 409, porque
/// liberaría la compra para escribir otro. Auditado.
/// </summary>
public sealed class BorrarMiComentarioHandler(
    ICuentaClienteRepositorio cuentas,
    ComentaristaDeLaCuenta comentarista,
    IComentarioRepositorio comentarios,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    TimeProvider reloj)
{
    public async Task<Resultado<Guid>> HandleAsync(string uid, Guid id, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<Guid>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var dueno = (await comentarista.ArmarAsync(cuenta, ct)).Dueno;

        // Antes de bloquear: un id ajeno no hace esperar a nadie ni se distingue de uno que no existe.
        if (await comentarios.ObtenerHechoAsync(dueno, id, ct) is null)
        {
            return Resultado<Guid>.Falla(ErroresDeComentario.Inexistente);
        }

        return await comentarios.EjecutarConComentarioBloqueadoAsync(id, token => BorrarAsync(dueno, id, token), ct);
    }

    private async Task<Resultado<Guid>> BorrarAsync(DuenoDeCompras dueno, Guid id, CancellationToken ct)
    {
        var comentario = await comentarios.ObtenerHechoAsync(dueno, id, ct);
        if (comentario is null)
        {
            return Resultado<Guid>.Falla(ErroresDeComentario.Inexistente);
        }

        if (comentario.FueQuitado)
        {
            return Resultado<Guid>.Falla(ErroresDeComentario.Quitado);
        }

        var ahora = reloj.GetUtcNow();
        comentario.BorrarPorElCliente(ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Comentario, id, AccionesAuditadas.BorradoPorElCliente, null, ahora));
        await comentarios.GuardarCambiosAsync(ct);
        return Resultado<Guid>.Ok(id);
    }
}
