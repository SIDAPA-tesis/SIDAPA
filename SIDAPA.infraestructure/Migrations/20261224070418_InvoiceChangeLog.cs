using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SIDAPA.infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceChangeLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ope_cambio_factura",
                schema: "sidapa",
                columns: table => new
                {
                    id_cambio = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    id_factura = table.Column<int>(type: "integer", nullable: false),
                    id_renglon = table.Column<int>(type: "integer", nullable: true),
                    campo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    valor_anterior = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    valor_nuevo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    id_usuario = table.Column<int>(type: "integer", nullable: false),
                    fecha = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ope_cambio_factura", x => x.id_cambio);
                    table.ForeignKey(
                        name: "fk_ope_cambio_factura_id_factura",
                        column: x => x.id_factura,
                        principalSchema: "sidapa",
                        principalTable: "ope_factura",
                        principalColumn: "id_factura",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ope_cambio_factura_id_renglon",
                        column: x => x.id_renglon,
                        principalSchema: "sidapa",
                        principalTable: "ope_renglon_factura",
                        principalColumn: "id_renglon",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_ope_cambio_factura_id_usuario",
                        column: x => x.id_usuario,
                        principalSchema: "sidapa",
                        principalTable: "ope_usuario",
                        principalColumn: "id_usuario",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ope_cambio_factura_1",
                schema: "sidapa",
                table: "ope_cambio_factura",
                columns: new[] { "id_factura", "fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_ope_cambio_factura_id_renglon",
                schema: "sidapa",
                table: "ope_cambio_factura",
                column: "id_renglon");

            migrationBuilder.CreateIndex(
                name: "IX_ope_cambio_factura_id_usuario",
                schema: "sidapa",
                table: "ope_cambio_factura",
                column: "id_usuario");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ope_cambio_factura",
                schema: "sidapa");
        }
    }
}
