using System.Net.Http.Json;
using System.Text.Json;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Lee la respuesta de /sesion según su discriminador "tipo": el DTO es abstracto y
/// System.Text.Json no puede instanciarlo directamente en el cliente de pruebas.
/// </summary>
internal static class SesionDtoPruebas
{
    // La API serializa en camelCase; sin esta opción el JsonElement suelto no enlaza los parámetros del record.
    private static readonly JsonSerializerOptions Opciones = new() { PropertyNameCaseInsensitive = true };

    public static async Task<SesionDto> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.EnsureSuccessStatusCode();
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("tipo").GetString() switch
        {
            "personal" => json.Deserialize<SesionDto.Personal>(Opciones)!,
            "cliente" => json.Deserialize<SesionDto.Cliente>(Opciones)!,
            var tipo => throw new InvalidOperationException($"Tipo de sesión desconocido: {tipo}"),
        };
    }

    public static async Task<SesionDto> LeerAsync(Task<HttpResponseMessage> respuesta) =>
        await LeerAsync(await respuesta);
}
