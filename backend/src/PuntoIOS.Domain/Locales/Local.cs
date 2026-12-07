using System.Globalization;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Domain.Locales;

/// <summary>
/// Local (sucursal) del negocio. En la etapa 1 existe uno solo, pero toda entidad operativa ya guarda su LocalId. Guarda
/// los ajustes de las reservas de celulares (Fase 9): el porcentaje de seña y las horas que dura una reserva, que el
/// personal precarga y puede cambiar en cada reserva.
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
}

public static class LocalesDeSistema
{
    /// <summary>Único local de la etapa 1 (se siembra en la base de datos).</summary>
    public static readonly Guid PrincipalId = new("0195a000-0000-7000-8000-0000000000a1");

    public const string PrincipalNombre = "Punto iOS";
}
