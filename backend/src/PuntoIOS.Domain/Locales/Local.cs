using System.Globalization;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Domain.Locales;

/// <summary>
/// Local (sucursal) del negocio. En la etapa 1 existe uno solo, pero toda entidad operativa ya guarda su LocalId. Guarda
/// los ajustes de las reservas de celulares (Fase 9): el porcentaje de seña y las horas que dura una reserva, que el
/// personal precarga y puede cambiar en cada reserva. También guarda los datos bancarios para cobrar por transferencia.
/// </summary>
public sealed class Local
{
    public const int PorcentajeSenaPorDefecto = 20;
    public const int PorcentajeSenaMinimo = 0;
    public const int PorcentajeSenaMaximo = 100;
    public const int HorasDeReservaPorDefecto = 72;
    public const int HorasDeReservaMinimas = 1;

    /// <summary>30 días: lo máximo que puede durar una reserva.</summary>
    public const int HorasDeReservaMaximas = 720;

    private Local()
    {
    }

    public Local(Guid id, string nombre)
    {
        Id = id;
        Nombre = nombre;
    }

    public Guid Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    /// <summary>Porcentaje del precio que se sugiere como seña al reservar un celular (0 a 100; por defecto 20).</summary>
    public int PorcentajeSenaReserva { get; private set; } = PorcentajeSenaPorDefecto;

    /// <summary>Horas que dura por defecto una reserva de celular (1 a 720; por defecto 72).</summary>
    public int HorasDeReserva { get; private set; } = HorasDeReservaPorDefecto;

    /// <summary>Datos bancarios para cobrar los pedidos por transferencia; los carga el dueño desde el panel.</summary>
    public string? TransferenciaAlias { get; private set; }

    public string? TransferenciaCbu { get; private set; }

    public string? TransferenciaTitular { get; private set; }

    public string? TransferenciaBanco { get; private set; }

    /// <summary>Opcional: el resto de los datos alcanza para transferir.</summary>
    public string? TransferenciaCuit { get; private set; }

    /// <summary>Los datos para transferir, o null si falta alguno de los obligatorios (no se ofrece la transferencia).</summary>
    public DatosParaTransferir? DatosParaTransferir =>
        TransferenciaAlias is { } alias && TransferenciaCbu is { } cbu
            && TransferenciaTitular is { } titular && TransferenciaBanco is { } banco
            ? new DatosParaTransferir(alias, cbu, titular, banco, TransferenciaCuit)
            : null;

    public static bool PorcentajeSenaEsValido(int porcentaje) =>
        porcentaje is >= PorcentajeSenaMinimo and <= PorcentajeSenaMaximo;

    public static bool HorasDeReservaSonValidas(int horas) => horas is >= HorasDeReservaMinimas and <= HorasDeReservaMaximas;

    /// <summary>
    /// Cambia los ajustes de las reservas y devuelve los campos que cambiaron (vacío si quedaron iguales). Lanza
    /// <see cref="ArgumentException"/> si alguno está fuera de rango.
    /// </summary>
    public IReadOnlyList<CambioDeCampo> CambiarAjustesDeReservas(int porcentajeSena, int horasDeReserva)
    {
        if (!PorcentajeSenaEsValido(porcentajeSena))
        {
            throw new ArgumentException("El porcentaje de seña va de 0 a 100.", nameof(porcentajeSena));
        }

        if (!HorasDeReservaSonValidas(horasDeReserva))
        {
            throw new ArgumentException("La reserva dura de 1 a 720 horas.", nameof(horasDeReserva));
        }

        var cambios = new List<CambioDeCampo>();
        if (porcentajeSena != PorcentajeSenaReserva)
        {
            cambios.Add(new CambioDeCampo(
                "porcentaje_sena",
                PorcentajeSenaReserva.ToString(CultureInfo.InvariantCulture),
                porcentajeSena.ToString(CultureInfo.InvariantCulture)));
            PorcentajeSenaReserva = porcentajeSena;
        }

        if (horasDeReserva != HorasDeReserva)
        {
            cambios.Add(new CambioDeCampo(
                "horas_de_reserva",
                HorasDeReserva.ToString(CultureInfo.InvariantCulture),
                horasDeReserva.ToString(CultureInfo.InvariantCulture)));
            HorasDeReserva = horasDeReserva;
        }

        return cambios;
    }

    /// <summary>
    /// Cambia los datos para transferir (null los quita todos) y devuelve los campos que cambiaron (vacío si quedaron
    /// iguales). Lanza <see cref="ArgumentException"/> si alguno no es válido, sin cambiar nada.
    /// </summary>
    public IReadOnlyList<CambioDeCampo> CambiarDatosParaTransferir(DatosParaTransferir? datos)
    {
        var nuevos = datos is null
            ? null
            : Locales.DatosParaTransferir.Normalizar(datos.Alias, datos.Cbu, datos.Titular, datos.Banco, datos.Cuit);

        var cambios = new List<CambioDeCampo>();
        TransferenciaAlias = Cambiar("transferencia_alias", TransferenciaAlias, nuevos?.Alias);
        TransferenciaCbu = Cambiar("transferencia_cbu", TransferenciaCbu, nuevos?.Cbu);
        TransferenciaTitular = Cambiar("transferencia_titular", TransferenciaTitular, nuevos?.Titular);
        TransferenciaBanco = Cambiar("transferencia_banco", TransferenciaBanco, nuevos?.Banco);
        TransferenciaCuit = Cambiar("transferencia_cuit", TransferenciaCuit, nuevos?.Cuit);
        return cambios;

        string? Cambiar(string campo, string? anterior, string? nuevo)
        {
            if (anterior != nuevo)
            {
                cambios.Add(new CambioDeCampo(campo, anterior, nuevo));
            }

            return nuevo;
        }
    }
}

public static class LocalesDeSistema
{
    /// <summary>Único local de la etapa 1 (se siembra en la base de datos).</summary>
    public static readonly Guid PrincipalId = new("0195a000-0000-7000-8000-0000000000a1");

    public const string PrincipalNombre = "Punto iOS";
}
