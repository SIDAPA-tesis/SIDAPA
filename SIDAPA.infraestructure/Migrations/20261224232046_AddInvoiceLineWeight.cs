using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIDAPA.infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInvoiceLineWeight : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "peso",
                schema: "sidapa",
                table: "ope_renglon_factura",
                type: "numeric(14,3)",
                precision: 14,
                scale: 3,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "peso",
                schema: "sidapa",
                table: "ope_renglon_factura");
        }
    }
}
