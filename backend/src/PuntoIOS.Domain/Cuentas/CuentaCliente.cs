using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Domain.Cuentas;

/// <summary>
/// Cuenta de Firebase que no pertenece al personal. No otorga permisos: solo identifica a la persona para el
/// portal y para que un administrador pueda pasarla a personal. Es del sistema entero, como los usuarios.
/// </summary>
public sealed class CuentaCliente
{
    public const int LargoMaximoFirebaseUid = 128;

    public const int LargoMaximoEmail = 254;

    public const int LargoMaximoNombre = 100;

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

    /// <summary>Indica si los datos que informa Firebase cambiaron respecto de los guardados.</summary>
    public bool Difiere(string email, bool emailVerificado, string? nombre) =>
        Email != Usuario.NormalizarEmail(email)
        || EmailVerificado != emailVerificado
        || Nombre != NormalizarNombre(nombre);

    /// <summary>Actualiza los datos con los del último ingreso.</summary>
    public void Refrescar(string email, bool emailVerificado, string? nombre, DateTimeOffset ahora)
    {
        var normalizado = Usuario.NormalizarEmail(email);
        if (normalizado.Length > LargoMaximoEmail)
        {
            throw new ArgumentException("El email es demasiado largo.", nameof(email));
        }

        Email = normalizado;
        EmailVerificado = emailVerificado;
        Nombre = NormalizarNombre(nombre);
        UltimoIngresoEn = ahora;
    }

    public void RegistrarIngreso(DateTimeOffset ahora) => UltimoIngresoEn = ahora;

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
}
