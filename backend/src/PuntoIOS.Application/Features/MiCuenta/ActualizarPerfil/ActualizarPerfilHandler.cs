using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.MiCuenta.ActualizarPerfil;

/// <summary>Datos del perfil. Nombre y apellido son obligatorios; el resto, opcional (vacío = sin dato).</summary>
public sealed record ActualizarPerfilCommand(
    string Uid,
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Localidad,
    string? Provincia);

/// <summary>
/// La persona guarda su perfil (<c>PUT /mi-cuenta/perfil</c>). 400 con un código por campo (el primero que no cumple):
/// <c>nombre_invalido</c>, <c>apellido_invalido</c>, <c>telefono_invalido</c>, <c>localidad_invalida</c> o
/// <c>provincia_invalida</c> (reglas en <see cref="CuentaCliente.CampoInvalidoDelPerfil"/>). Desde que guarda, el nombre
/// que informa Firebase ya no pisa el suyo. Queda auditado como <c>perfil_editado</c> con los campos que cambiaron (si no
/// cambió ninguno no se audita).
/// </summary>
public sealed class ActualizarPerfilHandler(
    ICuentaClienteRepositorio cuentas,
    IClienteRepositorio clientes,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    TimeProvider reloj)
{
    public const string NombreInvalido = "nombre_invalido";
    public const string ApellidoInvalido = "apellido_invalido";
    public const string TelefonoInvalido = "telefono_invalido";
    public const string LocalidadInvalida = "localidad_invalida";
    public const string ProvinciaInvalida = "provincia_invalida";

    public async Task<Resultado<PerfilDto>> HandleAsync(ActualizarPerfilCommand command, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(command.Uid, ct);
        if (cuenta is null)
        {
            return Resultado<PerfilDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var campo = CuentaCliente.CampoInvalidoDelPerfil(
            command.Nombre, command.Apellido, command.Telefono, command.Localidad, command.Provincia);
        if (campo is not null)
        {
            return Resultado<PerfilDto>.Falla(ErrorDelCampo(campo));
        }

        var ahora = reloj.GetUtcNow();
        var cambios = cuenta.ActualizarPerfil(
            command.Nombre, command.Apellido, command.Telefono, command.Localidad, command.Provincia, ahora);
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.CuentaCliente,
                cuenta.Id,
                AccionesAuditadas.PerfilEditado,
                null,
                ahora,
                cambios));
        }

        await cuentas.GuardarCambiosAsync(ct);
        return Resultado<PerfilDto>.Ok(await CuentaDelCliente.ArmarPerfilAsync(cuenta, clientes, ct));
    }

    private static Error ErrorDelCampo(string campo) =>
        campo switch
        {
            CamposDelPerfil.Nombre => new(
                TipoError.Validacion, NombreInvalido, "Escribí tu nombre (hasta 60 caracteres)."),
            CamposDelPerfil.Apellido => new(
                TipoError.Validacion, ApellidoInvalido, "Escribí tu apellido (hasta 60 caracteres)."),
            CamposDelPerfil.Telefono => new(
                TipoError.Validacion,
                TelefonoInvalido,
                "Revisá el teléfono: tiene que tener al menos 8 números (y hasta 30 caracteres)."),
            CamposDelPerfil.Localidad => new(
                TipoError.Validacion, LocalidadInvalida, "La localidad puede tener hasta 80 caracteres."),
            _ => new(TipoError.Validacion, ProvinciaInvalida, "Elegí una provincia de la lista."),
        };
}
