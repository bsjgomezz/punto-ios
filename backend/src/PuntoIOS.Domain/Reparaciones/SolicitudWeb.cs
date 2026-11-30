namespace PuntoIOS.Domain.Reparaciones;

/// <summary>
/// Lo que escribió quien hizo un pedido de reparación desde la web (S23.4). Se guarda con la orden para que Recepción
/// pueda compararlo con el cliente que se reutilizó (puede haber otro nombre para el mismo teléfono). Es dato del
/// formulario público: NUNCA se copia al DTO del portal del cliente.
/// </summary>
public sealed class SolicitudWeb
{
    private SolicitudWeb()
    {
    }

    public string Nombre { get; private set; } = string.Empty;

    public string Apellido { get; private set; } = string.Empty;

    public string Telefono { get; private set; } = string.Empty;

    public string Marca { get; private set; } = string.Empty;

    public string Modelo { get; private set; } = string.Empty;

    public DateTimeOffset CreadaEn { get; private set; }

    public static SolicitudWeb Crear(
        string nombre, string apellido, string telefono, string marca, string modelo, DateTimeOffset ahora) =>
        new()
        {
            Nombre = nombre.Trim(),
            Apellido = apellido.Trim(),
            Telefono = telefono.Trim(),
            Marca = marca.Trim(),
            Modelo = modelo.Trim(),
            CreadaEn = ahora,
        };
}
