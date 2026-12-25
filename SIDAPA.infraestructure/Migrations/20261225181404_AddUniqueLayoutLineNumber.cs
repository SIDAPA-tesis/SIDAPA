using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIDAPA.infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueLayoutLineNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ope_renglon_factura_id_factura",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.CreateIndex(
                name: "uq_ope_renglon_factura_1",
                schema: "sidapa",
                table: "ope_renglon_factura",
                columns: new[] { "id_factura", "numero_renglon" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_ope_renglon_factura_1",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.CreateIndex(
                name: "IX_ope_renglon_factura_id_factura",
                schema: "sidapa",
                table: "ope_renglon_factura",
                column: "id_factura");
        }
    }
}
