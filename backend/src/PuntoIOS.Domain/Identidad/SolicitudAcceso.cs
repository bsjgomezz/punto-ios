namespace PuntoIOS.Domain.Identidad;

/// <summary>
/// Cuenta de Firebase que intentó ingresar sin estar registrada como usuario. Queda pendiente para que un
/// administrador la habilite (registrando su email con un rol) o la descarte. No otorga ningún acceso por sí misma.
/// Es del sistema entero, como los usuarios: no pertenece a un local.
/// </summary>
public sealed class SolicitudAcceso
{
    public const int LargoMaximoFirebaseUid = 128;

    public const int LargoMaximoEmail = 254;

    public const int LargoMaximoNombre = 150;

    private SolicitudAcceso()
    {
    }

    public Guid Id { get; private set; }

    public string FirebaseUid { get; private set; } = string.Empty;

    /// <summary>Email normalizado (minúsculas, sin espacios), igual que en <see cref="Usuario"/>.</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>Si Firebase verificó el email. Sin verificar se puede registrar, pero no ingresa hasta verificarlo.</summary>
    public bool EmailVerificado { get; private set; }

    /// <summary>Nombre que informa Firebase (claim <c>name</c>); puede faltar.</summary>
    public string? Nombre { get; private set; }

    public DateTimeOffset CreadaEn { get; private set; }

    /// <summary>Último intento de ingreso registrado (se actualiza como mucho cada tanto, no en cada solicitud).</summary>
    public DateTimeOffset UltimaVezEn { get; private set; }

    public static SolicitudAcceso Registrar(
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

        var solicitud = new SolicitudAcceso
        {
            Id = Guid.CreateVersion7(),
            FirebaseUid = firebaseUid,
            CreadaEn = ahora,
        };
        solicitud.Refrescar(email, emailVerificado, nombre, ahora);
        return solicitud;
    }

    /// <summary>Indica si los datos que informa Firebase cambiaron respecto de los guardados.</summary>
    public bool Difiere(string email, bool emailVerificado, string? nombre) =>
        Email != Usuario.NormalizarEmail(email)
        || EmailVerificado != emailVerificado
        || Nombre != NormalizarNombre(nombre);

    /// <summary>Actualiza los datos con los del último intento de ingreso.</summary>
    public void Refrescar(string email, bool emailVerificado, string? nombre, DateTimeOffset ahora)
    {
        var emailNormalizado = Usuario.NormalizarEmail(email);
        if (emailNormalizado.Length == 0 || emailNormalizado.Length > LargoMaximoEmail)
        {
            throw new ArgumentException("El email no es válido.", nameof(email));
        }

        Email = emailNormalizado;
        EmailVerificado = emailVerificado;
        Nombre = NormalizarNombre(nombre);
        UltimaVezEn = ahora;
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
}
