namespace PuntoIOS.Domain.Identidad;

/// <summary>Roles que vienen con el sistema. Los identificadores son fijos para poder sembrarlos y referenciarlos.</summary>
public static class RolesDeSistema
{
    public static readonly Guid AdministradorId = new("0195a000-0000-7000-8000-000000000001");
    public static readonly Guid RecepcionVentasId = new("0195a000-0000-7000-8000-000000000002");
    public static readonly Guid TecnicoId = new("0195a000-0000-7000-8000-000000000003");
    public static readonly Guid GestionId = new("0195a000-0000-7000-8000-000000000004");
    public static readonly Guid Admin2Id = new("0195a000-0000-7000-8000-000000000005");

    public const string Administrador = "Administrador";
    public const string RecepcionVentas = "Recepción/Ventas";
    public const string Tecnico = "Técnico";
    public const string Gestion = "Gestión";
    public const string Admin2 = "Admin2";
}
