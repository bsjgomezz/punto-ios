using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Testeos.Puertos;
using PuntoIOS.Domain.Testeos;

namespace PuntoIOS.Application.Features.Testeos;

/// <summary>Testeo recién iniciado. El <c>Codigo</c> solo se devuelve acá: después no se puede volver a ver.</summary>
public sealed record TesteoIniciadoDto(Guid Id, string Codigo, DateTimeOffset VenceEn);

/// <summary>Lo que ve el iPhone al abrir el testeo: nada del cliente, ni IMEI, ni precios.</summary>
public sealed record TesteoPublicoDto(string Equipo, DateTimeOffset VenceEn);

/// <summary><c>Resultado</c>: <c>anda</c>, <c>falla</c> o <c>sin_probar</c>.</summary>
public sealed record PruebaDeTesteoDto(string Codigo, string Nombre, string Resultado);

/// <summary>Testeo completado, para las fichas del panel.</summary>
public sealed record TesteoDto(
    Guid Id, DateTimeOffset CompletadoEn, string? IniciadoPor, IReadOnlyList<PruebaDeTesteoDto> Pruebas, string? Notas)
{
    public static TesteoDto Desde(TesteoConAutor fila) => new(
        fila.Testeo.Id,
        fila.Testeo.CompletadoEn!.Value,
        fila.IniciadoPor,
        fila.Testeo.Resultados.Select(r => new PruebaDeTesteoDto(r.Codigo, NombreDe(r.Codigo), r.Resultado)).ToList(),
        fila.Testeo.Notas);

    /// <summary>Una prueba que se retiró del catálogo se muestra con su código.</summary>
    internal static string NombreDe(string codigo) =>
        PruebasDeTesteo.Catalogo.FirstOrDefault(p => p.Codigo == codigo).Nombre ?? codigo;
}

internal static class TesteosErrores
{
    public static Error FichaInexistente() =>
        new(TipoError.NoEncontrado, "ficha_inexistente", "No se encontró el equipo.");

    /// <summary>El mismo para un código mal escrito, inexistente, vencido o reemplazado por otro.</summary>
    public static Error NoDisponible() =>
        new(TipoError.NoEncontrado, "testeo_no_disponible", "El código no existe o ya venció. Pedí uno nuevo desde la ficha del equipo.");

    public static Error YaGuardado() =>
        new(TipoError.Conflicto, "testeo_ya_guardado", "Este testeo ya se guardó. Para repetirlo, pedí un código nuevo.");

    public static Error ResultadosInvalidos() =>
        new(TipoError.Validacion, "resultados_invalidos", "Los resultados del testeo no son válidos.");

    public static Error Vacio() =>
        new(TipoError.Validacion, "testeo_vacio", "Hacé por lo menos una prueba antes de guardar.");

    public static Error Notas() =>
        new(TipoError.Validacion, "notas_invalidas", $"La nota admite hasta {Testeo.LargoMaximoNotas} caracteres.");
}
