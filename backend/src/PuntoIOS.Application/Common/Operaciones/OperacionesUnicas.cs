using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using PuntoIOS.Application.Common.Results;

namespace PuntoIOS.Application.Common.Operaciones;

/// <summary>
/// Registra una sola vez cada envío de la pantalla. El id lo genera la pantalla al abrir el formulario y lo repite al
/// reintentar (se cortó internet y no supo si se guardó). Reglas:
/// <list type="bullet">
/// <item>Sin id (la versión anterior de la página): se registra, como siempre.</item>
/// <item>Id nuevo: se registra. Si se rechaza, el id queda libre para volver a mandar el formulario corregido.</item>
/// <item>El mismo id con el mismo contenido: devuelve lo que se registró la primera vez, sin registrar nada, también si las
/// dos solicitudes llegan a la vez.</item>
/// <item>El mismo id con otro contenido o en otra operación: 409 <see cref="Codigo"/>, sin registrar nada.</item>
/// </list>
/// Corre dentro de la transacción de quien llama y antes que cualquier otro bloqueo.
/// </summary>
public sealed class OperacionesUnicas(IOperacionesRepositorio operaciones, TimeProvider reloj)
{
    public const string Codigo = "operacion_repetida";

    private static readonly JsonSerializerOptions Formato = new() { Converters = { new SinCerosDeMas() } };

    /// <param name="contenido">Lo que se mandó (sin el id). No tiene que llevar secretos: la huella se guarda.</param>
    /// <param name="idDe">Id de lo registrado, para poder devolverlo después.</param>
    /// <param name="recuperar">Arma la respuesta de lo que ya se registró con ese id.</param>
    /// <param name="registrar">Registra y guarda.</param>
    public async Task<Resultado<T>> EjecutarAsync<T>(
        Guid? operacionId,
        string tipo,
        object contenido,
        Func<T, Guid> idDe,
        Func<Guid, CancellationToken, Task<Resultado<T>>> recuperar,
        Func<CancellationToken, Task<Resultado<T>>> registrar,
        CancellationToken ct)
    {
        if (operacionId is not { } id || id == Guid.Empty)
        {
            return await registrar(ct);
        }

        var huella = Huella(contenido);
        if (await operaciones.ReservarAsync(id, tipo, huella, reloj.GetUtcNow(), ct) is { } previa)
        {
            return previa.Tipo == tipo && previa.Huella == huella
                ? await recuperar(previa.ResultadoId, ct)
                : Resultado<T>.Falla(Repetida());
        }

        var resultado = await registrar(ct);
        if (resultado.EsExitoso)
        {
            await operaciones.CompletarAsync(id, idDe(resultado.Valor!), ct);
        }
        else
        {
            await operaciones.SoltarAsync(id, ct);
        }

        return resultado;
    }

    public static Error Repetida() => new(
        TipoError.Conflicto,
        Codigo,
        "Esto ya se había registrado, con otros datos. Fijate en la lista cómo quedó antes de cargarlo de nuevo.");

    /// <summary>SHA-256 de lo que se mandó. 100 y 100,00 son lo mismo.</summary>
    internal static string Huella(object contenido) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(contenido, contenido.GetType(), Formato)));

    private sealed class SinCerosDeMas : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions opciones) => reader.GetDecimal();

        public override void Write(Utf8JsonWriter writer, decimal valor, JsonSerializerOptions opciones) =>
            writer.WriteStringValue(valor.ToString("0.############################", CultureInfo.InvariantCulture));
    }
}
