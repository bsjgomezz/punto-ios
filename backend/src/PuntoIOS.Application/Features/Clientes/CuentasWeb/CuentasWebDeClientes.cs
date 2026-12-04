using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.MiCuenta.VincularReparaciones;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.Clientes.CuentasWeb;

/// <summary>
/// Errores y auditoría comunes de las cuentas web vistas desde Clientes (S23.8b). Los códigos de vínculo son los mismos
/// que usa "Mi cuenta" (<see cref="VincularReparacionesHandler"/>); la regla del vínculo vive en
/// <see cref="CuentaCliente.Vincular"/> y en el índice único de <c>cuentas_cliente.cliente_id</c>.
/// </summary>
internal static class CuentasWebDeClientes
{
    public const string FichaVinculadaAOtraCuenta = "ficha_vinculada_a_otra_cuenta";

    public const string SinPermisoParaAnular = "sin_permiso_anular";

    public static readonly Error ErrorCuentaInexistente =
        new(TipoError.NoEncontrado, CuentaDelCliente.CuentaInexistente, "La cuenta web no existe.");

    public static readonly Error ErrorCuentaYaVinculada =
        new(TipoError.Conflicto, VincularReparacionesHandler.CuentaYaVinculada, "Esa cuenta web ya está vinculada con otra ficha.");

    public static readonly Error ErrorClienteYaVinculado =
        new(TipoError.Conflicto, VincularReparacionesHandler.ClienteYaVinculado, "Esa ficha ya está vinculada con otra cuenta web.");

    public static readonly Error ErrorFichaVinculadaAOtraCuenta =
        new(
            TipoError.Conflicto,
            FichaVinculadaAOtraCuenta,
            "La ficha que querés anular está vinculada con otra cuenta web. Desvinculala primero.");

    public static readonly Error ErrorSinPermisoParaAnular =
        new(TipoError.Prohibido, SinPermisoParaAnular, "No tenés permiso para anular fichas de clientes.");

    /// <summary>
    /// Vincula la cuenta con la ficha (o la pasa de otra ficha a esta) y deja la auditoría en la cuenta (<c>vinculada</c>,
    /// cambio "cliente" de la ficha anterior a la nueva) y, si <paramref name="auditarEnLaFicha"/>, en la ficha
    /// (<c>cuenta_web_vinculada</c> con el email). No guarda.
    /// </summary>
    public static void Vincular(
        CuentaCliente cuenta,
        Cliente cliente,
        bool auditarEnLaFicha,
        IAuditoriaRepositorio auditoria,
        ILocalActual local,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        var anterior = cuenta.ClienteId;
        if (anterior is not null && anterior != cliente.Id)
        {
            cuenta.Desvincular();
        }

        cuenta.Vincular(cliente.Id, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.CuentaCliente,
            cuenta.Id,
            AccionesAuditadas.Vinculada,
            usuarioId,
            ahora,
            [new CambioDeCampo("cliente", anterior?.ToString(), cliente.Id.ToString())]));

        if (auditarEnLaFicha)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Cliente,
                cliente.Id,
                AccionesAuditadas.CuentaWebVinculada,
                usuarioId,
                ahora,
                [new CambioDeCampo("cuenta_web", null, cuenta.Email)]));
        }
    }
}
