using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIDAPA.infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFieldConfidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "confianza_campos",
                schema: "sidapa",
                table: "ope_renglon_factura",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");

            migrationBuilder.AddColumn<string>(
                name: "confianza_campos",
                schema: "sidapa",
                table: "ope_factura",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "confianza_campos",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.DropColumn(
                name: "confianza_campos",
                schema: "sidapa",
                table: "ope_factura");
        }
    }
}
