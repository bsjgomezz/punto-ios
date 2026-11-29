using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EstadoFisicoSellado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // "Como nuevo" pasa a llamarse "Sellado" en la escala de estado físico.
            migrationBuilder.Sql("UPDATE celulares_en_venta SET estado_fisico = 'sellado' WHERE estado_fisico = 'como_nuevo';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE celulares_en_venta SET estado_fisico = 'como_nuevo' WHERE estado_fisico = 'sellado';");
        }
    }
}
