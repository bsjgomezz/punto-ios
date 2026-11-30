using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.ObtenerSesion;

/// <summary>
/// Caso de uso de <c>GET /sesion</c>. Cualquier token válido tiene respuesta: el personal activo entra al panel y
/// cualquiera otro (cuenta nueva, desactivada o de otro uid con el mismo email) es una cuenta de cliente.
/// </summary>
public sealed class ObtenerSesionHandler(
    IUsuarioRepositorio usuarios,
    ICuentaClienteRepositorio cuentas,
    TimeProvider reloj)
{
    /// <summary>El último ingreso se escribe como mucho cada 15 minutos, también en cuentas de cliente.</summary>
    public static readonly TimeSpan IntervaloRegistroIngreso = TimeSpan.FromMinutes(15);

    public async Task<SesionDto> HandleAsync(CurrentUser identidad, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();

        var usuario = await usuarios.ObtenerPorFirebaseUidAsync(identidad.Uid, ct);
        if (usuario is not null && usuario.Activo)
        {
            return new SesionDto.Personal(
                usuario.Nombre,
                usuario.Rol.Nombre,
                usuario.Rol.CodigosDePermisos());
        }

        var cuenta = await ObtenerOCrearAsync(identidad, ahora, ct);
        await ActualizarCuentaAsync(cuenta, identidad, ahora, ct);
        return new SesionDto.Cliente(cuenta.Email, cuenta.Nombre);
    }

    private async Task<CuentaCliente> ObtenerOCrearAsync(CurrentUser identidad, DateTimeOffset ahora, CancellationToken ct)
    {
        var existente = await cuentas.ObtenerPorFirebaseUidAsync(identidad.Uid, ct);
        if (existente is not null)
        {
            return existente;
        }

        var cuenta = CuentaCliente.Crear(
            identidad.Uid,
            identidad.Email ?? string.Empty,
            identidad.EmailVerified,
            identidad.Name,
            ahora);
        cuentas.Agregar(cuenta);

        try
        {
            await cuentas.GuardarCambiosAsync(ct);
            return cuenta;
        }
        catch (ConflictoDeCuentaException)
        {
            // Dos pedidos simultáneos: el índice único deja pasar uno solo. El otro lee la cuenta ganadora.
            return await cuentas.ObtenerPorFirebaseUidAsync(identidad.Uid, ct)
                ?? throw new InvalidOperationException("La cuenta en conflicto no se pudo leer.");
        }
    }

    private async Task ActualizarCuentaAsync(
        CuentaCliente cuenta,
        CurrentUser identidad,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var email = identidad.Email ?? string.Empty;
        var cambio = cuenta.Difiere(email, identidad.EmailVerified, identidad.Name);
        var ingresoVencido = ahora - cuenta.UltimoIngresoEn > IntervaloRegistroIngreso;

        if (cambio)
        {
            cuenta.Refrescar(email, identidad.EmailVerified, identidad.Name, ahora);
        }
        else if (ingresoVencido)
        {
            cuenta.RegistrarIngreso(ahora);
        }
        else
        {
            return;
        }

        await cuentas.GuardarCambiosAsync(ct);
    }
}
