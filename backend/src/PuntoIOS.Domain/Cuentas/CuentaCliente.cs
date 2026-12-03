using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Domain.Cuentas;

/// <summary>
/// Cuenta de Firebase que no pertenece al personal. No otorga permisos: solo identifica a la persona para el
/// portal y para que un administrador pueda pasarla a personal. Es del sistema entero, como los usuarios.
/// <para>
/// Perfil (S23.8): la persona completa nombre, apellido, teléfono, localidad y provincia, sube una foto y puede vincular
/// la cuenta con su ficha de cliente del taller (<see cref="ClienteId"/>) escribiendo una vez su código de seguimiento.
/// Desde que guarda el perfil (<see cref="PerfilEditadoEn"/>), el nombre que informa Firebase ya no pisa el suyo.
/// </para>
/// </summary>
public sealed class CuentaCliente
{
    public const int LargoMaximoFirebaseUid = 128;

    public const int LargoMaximoEmail = 254;

    public const int LargoMaximoNombre = 100;

    /// <summary>Largo máximo del nombre al guardar el perfil (la columna admite <see cref="LargoMaximoNombre"/>).</summary>
    public const int LargoMaximoNombrePerfil = 60;

    public const int LargoMaximoApellido = 60;

    /// <summary>El teléfono se guarda tal como lo escribió la persona (recortado), hasta este largo.</summary>
    public const int LargoMaximoTelefono = 30;

    /// <summary>Dígitos mínimos del teléfono normalizado con <see cref="Cliente.NormalizarTelefono"/>.</summary>
    public const int MinimoDigitosTelefono = 8;

    public const int LargoMaximoLocalidad = 80;

    public const int LargoMaximoFotoClave = 200;

    private CuentaCliente()
    {
    }

    public Guid Id { get; private set; }

    public string FirebaseUid { get; private set; } = string.Empty;

    /// <summary>Email normalizado (minúsculas, sin espacios), igual que en <see cref="Usuario"/>. Puede faltar.</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>Si Firebase verificó el email. No habilita el panel: solo se muestra en la gestión de cuentas.</summary>
    public bool EmailVerificado { get; private set; }

    /// <summary>Nombre que informa Firebase (claim <c>name</c>); puede faltar.</summary>
    public string? Nombre { get; private set; }

    public DateTimeOffset CreadaEn { get; private set; }

    public DateTimeOffset UltimoIngresoEn { get; private set; }

    public string? Apellido { get; private set; }

    /// <summary>Teléfono (WhatsApp) tal como lo escribió la persona, recortado. Opcional.</summary>
    public string? Telefono { get; private set; }

    public string? Localidad { get; private set; }

    /// <summary>Código del catálogo <see cref="Provincias"/>. Opcional.</summary>
    public string? Provincia { get; private set; }

    /// <summary>Clave de la foto en el almacén de archivos (la genera el sistema), o null si no tiene foto.</summary>
    public string? FotoClave { get; private set; }

    /// <summary>Cuándo se cambió la foto por última vez; sirve de versión para la caché del navegador.</summary>
    public DateTimeOffset? FotoActualizadaEn { get; private set; }

    /// <summary>Primera vez (y siguientes) que la persona guardó su perfil. Desde ahí Firebase no pisa el nombre.</summary>
    public DateTimeOffset? PerfilEditadoEn { get; private set; }

    /// <summary>Ficha de cliente del taller vinculada con el código de seguimiento, o null si no está vinculada.</summary>
    public Guid? ClienteId { get; private set; }

    public DateTimeOffset? VinculadaEn { get; private set; }

    public bool TieneFoto => FotoClave is not null;

    public bool EstaVinculada => ClienteId is not null;

    public static CuentaCliente Crear(
        string firebaseUid,
        string email,
        bool emailVerificado,
        string? nombre,
        DateTimeOffset ahora)
    {
        if (string.IsNullOrWhiteSpace(firebaseUid) || firebaseUid.Length > LargoMaximoFirebaseUid)
        {
            throw new ArgumentException("El uid no es válido.", nameof(firebaseUid));
        }

        var cuenta = new CuentaCliente
        {
            Id = Guid.CreateVersion7(),
            FirebaseUid = firebaseUid,
            CreadaEn = ahora,
        };
        cuenta.Refrescar(email, emailVerificado, nombre, ahora);
        return cuenta;
    }

    /// <summary>
    /// Indica si los datos que informa Firebase cambiaron respecto de los guardados. Con el perfil ya editado el nombre
    /// no cuenta: es el que eligió la persona.
    /// </summary>
    public bool Difiere(string email, bool emailVerificado, string? nombre) =>
        Email != Usuario.NormalizarEmail(email)
        || EmailVerificado != emailVerificado
        || (PerfilEditadoEn is null && Nombre != NormalizarNombre(nombre));

    /// <summary>
    /// Actualiza los datos con los del último ingreso. El nombre solo se toma de Firebase mientras la persona no haya
    /// guardado su perfil (<see cref="PerfilEditadoEn"/> null).
    /// </summary>
    public void Refrescar(string email, bool emailVerificado, string? nombre, DateTimeOffset ahora)
    {
        var normalizado = Usuario.NormalizarEmail(email);
        if (normalizado.Length > LargoMaximoEmail)
        {
            throw new ArgumentException("El email es demasiado largo.", nameof(email));
        }

        Email = normalizado;
        EmailVerificado = emailVerificado;
        if (PerfilEditadoEn is null)
        {
            Nombre = NormalizarNombre(nombre);
        }

        UltimoIngresoEn = ahora;
    }

    public void RegistrarIngreso(DateTimeOffset ahora) => UltimoIngresoEn = ahora;

    /// <summary>
    /// Primer campo inválido del perfil (ver <see cref="CamposDelPerfil"/>), o null si todo es válido. Reglas: nombre y
    /// apellido obligatorios, de 1 a 60 caracteres sin contar espacios de los extremos; teléfono opcional, hasta 30
    /// caracteres y con al menos 8 dígitos según <see cref="Cliente.NormalizarTelefono"/>; localidad opcional, hasta 80;
    /// provincia opcional, un código del catálogo <see cref="Provincias"/>.
    /// </summary>
    public static string? CampoInvalidoDelPerfil(
        string? nombre, string? apellido, string? telefono, string? localidad, string? provincia)
    {
        var nombreLimpio = nombre?.Trim();
        if (string.IsNullOrEmpty(nombreLimpio) || nombreLimpio.Length > LargoMaximoNombrePerfil)
        {
            return CamposDelPerfil.Nombre;
        }

        var apellidoLimpio = apellido?.Trim();
        if (string.IsNullOrEmpty(apellidoLimpio) || apellidoLimpio.Length > LargoMaximoApellido)
        {
            return CamposDelPerfil.Apellido;
        }

        var telefonoLimpio = VacioANulo(telefono);
        if (telefonoLimpio is not null
            && (telefonoLimpio.Length > LargoMaximoTelefono
                || Cliente.NormalizarTelefono(telefonoLimpio).Length < MinimoDigitosTelefono))
        {
            return CamposDelPerfil.Telefono;
        }

        var localidadLimpia = VacioANulo(localidad);
        if (localidadLimpia is not null && localidadLimpia.Length > LargoMaximoLocalidad)
        {
            return CamposDelPerfil.Localidad;
        }

        var provinciaLimpia = NormalizarProvincia(provincia);
        if (provinciaLimpia is not null && !Provincias.Existe(provinciaLimpia))
        {
            return CamposDelPerfil.Provincia;
        }

        return null;
    }

    /// <summary>
    /// Guarda el perfil que completó la persona y devuelve solo los campos que cambiaron (para la auditoría). Marca
    /// <see cref="PerfilEditadoEn"/> aunque no cambie nada: desde ahora Firebase ya no pisa el nombre. Los opcionales
    /// vacíos quedan en null. Lanza <see cref="ArgumentException"/> si algún dato no cumple
    /// <see cref="CampoInvalidoDelPerfil"/> (el caso de uso lo valida antes para responder un error por campo).
    /// </summary>
    public IReadOnlyList<CambioDeCampo> ActualizarPerfil(
        string? nombre,
        string? apellido,
        string? telefono,
        string? localidad,
        string? provincia,
        DateTimeOffset ahora)
    {
        if (CampoInvalidoDelPerfil(nombre, apellido, telefono, localidad, provincia) is { } campo)
        {
            throw new ArgumentException($"El campo {campo} no es válido.", campo);
        }

        var cambios = new List<CambioDeCampo>();

        var nombreNuevo = nombre!.Trim();
        if (nombreNuevo != Nombre)
        {
            cambios.Add(new CambioDeCampo(CamposDelPerfil.Nombre, Nombre, nombreNuevo));
            Nombre = nombreNuevo;
        }

        var apellidoNuevo = apellido!.Trim();
        if (apellidoNuevo != Apellido)
        {
            cambios.Add(new CambioDeCampo(CamposDelPerfil.Apellido, Apellido, apellidoNuevo));
            Apellido = apellidoNuevo;
        }

        var telefonoNuevo = VacioANulo(telefono);
        if (telefonoNuevo != Telefono)
        {
            cambios.Add(new CambioDeCampo(CamposDelPerfil.Telefono, Telefono, telefonoNuevo));
            Telefono = telefonoNuevo;
        }

        var localidadNueva = VacioANulo(localidad);
        if (localidadNueva != Localidad)
        {
            cambios.Add(new CambioDeCampo(CamposDelPerfil.Localidad, Localidad, localidadNueva));
            Localidad = localidadNueva;
        }

        var provinciaNueva = NormalizarProvincia(provincia);
        if (provinciaNueva != Provincia)
        {
            cambios.Add(new CambioDeCampo(CamposDelPerfil.Provincia, Provincia, provinciaNueva));
            Provincia = provinciaNueva;
        }

        PerfilEditadoEn = ahora;
        return cambios;
    }

    /// <summary>
    /// Reemplaza la foto por la de <paramref name="clave"/> (ya guardada en el almacén) y devuelve la clave anterior, para
    /// borrar ese archivo, o null si no tenía.
    /// </summary>
    public string? CambiarFoto(string clave, DateTimeOffset ahora)
    {
        if (string.IsNullOrWhiteSpace(clave) || clave.Length > LargoMaximoFotoClave)
        {
            throw new ArgumentException("La clave de la foto no es válida.", nameof(clave));
        }

        var anterior = FotoClave;
        FotoClave = clave;
        FotoActualizadaEn = ahora;
        return anterior;
    }

    /// <summary>Quita la foto y devuelve la clave que tenía (para borrar el archivo), o null si no tenía.</summary>
    public string? QuitarFoto()
    {
        var anterior = FotoClave;
        FotoClave = null;
        FotoActualizadaEn = null;
        return anterior;
    }

    /// <summary>
    /// Vincula la cuenta con la ficha de cliente. Volver a vincular la misma ficha no cambia nada; otra ficha, con una ya
    /// vinculada, es un error (primero hay que desvincular).
    /// </summary>
    public void Vincular(Guid clienteId, DateTimeOffset ahora)
    {
        if (clienteId == Guid.Empty)
        {
            throw new ArgumentException("La ficha de cliente no es válida.", nameof(clienteId));
        }

        if (ClienteId == clienteId)
        {
            return;
        }

        if (ClienteId is not null)
        {
            throw new InvalidOperationException("La cuenta ya está vinculada con otra ficha de cliente.");
        }

        ClienteId = clienteId;
        VinculadaEn = ahora;
    }

    /// <summary>Quita el vínculo y devuelve la ficha que estaba vinculada, o null si no había ninguna.</summary>
    public Guid? Desvincular()
    {
        var anterior = ClienteId;
        ClienteId = null;
        VinculadaEn = null;
        return anterior;
    }

    /// <summary>Sin espacios sobrantes, vacío como null y recortado al largo máximo de la columna.</summary>
    public static string? NormalizarNombre(string? nombre)
    {
        var limpio = nombre?.Trim();
        if (string.IsNullOrEmpty(limpio))
        {
            return null;
        }

        return limpio.Length > LargoMaximoNombre ? limpio[..LargoMaximoNombre].TrimEnd() : limpio;
    }

    private static string? VacioANulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    /// <summary>Código de provincia sin espacios y en minúsculas; vacío como null.</summary>
    private static string? NormalizarProvincia(string? provincia) => VacioANulo(provincia)?.ToLowerInvariant();
}

/// <summary>Nombres de los campos del perfil, tal como van en la auditoría y en los errores de validación.</summary>
public static class CamposDelPerfil
{
    public const string Nombre = "nombre";
    public const string Apellido = "apellido";
    public const string Telefono = "telefono";
    public const string Localidad = "localidad";
    public const string Provincia = "provincia";
}
