using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace PuntoIOS.Api.Seguridad;

/// <summary>
/// Rechaza con 400 los textos con caracteres nulos o de control, que PostgreSQL no guarda (daban 500) o que solo sirven para
/// ensuciar registros. Es una sola regla para toda la API: la dirección y los filtros, los cuerpos JSON y los formularios. El
/// salto de línea y la tabulación sí se aceptan: las notas tienen renglones.
/// </summary>
public static class TextosSinControles
{
    public static bool EsValido(string? texto) => texto is null || !texto.Any(EsDeControl);

    /// <summary>El mismo texto sin esos caracteres, para lo que no escribió la persona en un formulario.</summary>
    public static string? Limpiar(string? texto) =>
        EsValido(texto) ? texto : new string(texto!.Where(c => !EsDeControl(c)).ToArray());

    /// <summary>Revisa la dirección y sus filtros antes de llegar a la ruta (responde <c>texto_invalido</c>).</summary>
    public static IApplicationBuilder UseTextosSinControles(this IApplicationBuilder app) =>
        app.Use((http, seguir) =>
            EsValido(http.Request.Path.Value) && http.Request.Query.All(q => EsValido(q.Key) && q.Value.All(EsValido))
                ? seguir(http)
                : ErroresDeLaApi.TextoInvalidoAsync(http));

    public static IMvcBuilder AddTextosSinControles(this IMvcBuilder controladores) =>
        controladores
            .AddMvcOptions(o => o.Filters.Add<Formularios>())
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new EnJson()));

    private static bool EsDeControl(char c) => char.IsControl(c) && c is not ('\n' or '\r' or '\t');

    /// <summary>Al leer un JSON con un texto así falla la lectura, y la API responde su 400 de siempre para un cuerpo mal armado.</summary>
    private sealed class EnJson : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions opciones) => Leer(ref reader);

        public override void Write(Utf8JsonWriter writer, string valor, JsonSerializerOptions opciones) => writer.WriteStringValue(valor);

        public override string ReadAsPropertyName(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions opciones) => Leer(ref reader)!;

        public override void WriteAsPropertyName(Utf8JsonWriter writer, string valor, JsonSerializerOptions opciones) =>
            writer.WritePropertyName(valor);

        private static string? Leer(ref Utf8JsonReader reader)
        {
            // Un número o un objeto donde va un texto sigue siendo un error de formato.
            if (reader.TokenType is not (JsonTokenType.String or JsonTokenType.PropertyName))
            {
                throw new JsonException();
            }

            var texto = reader.GetString();
            return EsValido(texto) ? texto : throw new JsonException("El texto tiene caracteres que no se pueden usar.");
        }
    }

    /// <summary>Los campos de texto de un formulario con archivos, ya leído para armar los datos de la acción.</summary>
    private sealed class Formularios : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext contexto)
        {
            var pedido = contexto.HttpContext.Request;
            if (pedido.HasFormContentType && !pedido.Form.All(c => EsValido(c.Key) && c.Value.All(EsValido)))
            {
                contexto.Result = new BadRequestObjectResult(ErroresDeLaApi.ProblemaDeTextoInvalido());
            }
        }

        public void OnActionExecuted(ActionExecutedContext contexto)
        {
        }
    }
}
