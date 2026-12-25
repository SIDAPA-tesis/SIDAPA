using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SIDAPA.infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInvoiceLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "aplica_tlc",
                schema: "sidapa",
                table: "ope_renglon_factura",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "descripcion_espanol",
                schema: "sidapa",
                table: "ope_renglon_factura",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "fraccion",
                schema: "sidapa",
                table: "ope_renglon_factura",
                type: "character(8)",
                fixedLength: true,
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nico",
                schema: "sidapa",
                table: "ope_renglon_factura",
                type: "character(2)",
                fixedLength: true,
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "numero_renglon",
                schema: "sidapa",
                table: "ope_renglon_factura",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "clave_metodo_valoracion",
                schema: "sidapa",
                table: "ope_factura",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "clave_pais_facturacion",
                schema: "sidapa",
                table: "ope_factura",
                type: "character(3)",
                fixedLength: true,
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "embalajes",
                schema: "sidapa",
                table: "ope_factura",
                type: "numeric(16,2)",
                precision: 16,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "fletes",
                schema: "sidapa",
                table: "ope_factura",
                type: "numeric(16,2)",
                precision: 16,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "otros_incrementables",
                schema: "sidapa",
                table: "ope_factura",
                type: "numeric(16,2)",
                precision: 16,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "seguros",
                schema: "sidapa",
                table: "ope_factura",
                type: "numeric(16,2)",
                precision: 16,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ope_fila_no_cargada",
                schema: "sidapa",
                columns: table => new
                {
                    id_fila_no_cargada = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    id_documento = table.Column<int>(type: "integer", nullable: false),
                    hoja = table.Column<string>(type: "character varying(31)", maxLength: 31, nullable: false),
                    fila = table.Column<int>(type: "integer", nullable: false),
                    numero_factura = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    numero_renglon = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ope_fila_no_cargada", x => x.id_fila_no_cargada);
                    table.ForeignKey(
                        name: "fk_ope_fila_no_cargada_id_documento",
                        column: x => x.id_documento,
                        principalSchema: "sidapa",
                        principalTable: "ope_documento",
                        principalColumn: "id_documento",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ope_identificador_renglon",
                schema: "sidapa",
                columns: table => new
                {
                    id_identificador_renglon = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    id_renglon = table.Column<int>(type: "integer", nullable: false),
                    clave = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    complemento1 = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    complemento2 = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    complemento3 = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ope_identificador_renglon", x => x.id_identificador_renglon);
                    table.ForeignKey(
                        name: "fk_ope_identificador_renglon_id_renglon",
                        column: x => x.id_renglon,
                        principalSchema: "sidapa",
                        principalTable: "ope_renglon_factura",
                        principalColumn: "id_renglon",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ope_permiso_renglon",
                schema: "sidapa",
                columns: table => new
                {
                    id_permiso_renglon = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    id_renglon = table.Column<int>(type: "integer", nullable: false),
                    clave = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    firma_descargo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    numero_permiso = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    valor_dolares = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: true),
                    cantidad = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ope_permiso_renglon", x => x.id_permiso_renglon);
                    table.ForeignKey(
                        name: "fk_ope_permiso_renglon_id_renglon",
                        column: x => x.id_renglon,
                        principalSchema: "sidapa",
                        principalTable: "ope_renglon_factura",
                        principalColumn: "id_renglon",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ope_serie_renglon",
                schema: "sidapa",
                columns: table => new
                {
                    id_serie_renglon = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    id_renglon = table.Column<int>(type: "integer", nullable: false),
                    marca = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    modelo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    submodelo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    numero_serie = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ope_serie_renglon", x => x.id_serie_renglon);
                    table.ForeignKey(
                        name: "fk_ope_serie_renglon_id_renglon",
                        column: x => x.id_renglon,
                        principalSchema: "sidapa",
                        principalTable: "ope_renglon_factura",
                        principalColumn: "id_renglon",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ope_factura_clave_pais_facturacion",
                schema: "sidapa",
                table: "ope_factura",
                column: "clave_pais_facturacion");

            migrationBuilder.CreateIndex(
                name: "IX_ope_fila_no_cargada_id_documento",
                schema: "sidapa",
                table: "ope_fila_no_cargada",
                column: "id_documento");

            migrationBuilder.CreateIndex(
                name: "IX_ope_identificador_renglon_id_renglon",
                schema: "sidapa",
                table: "ope_identificador_renglon",
                column: "id_renglon");

            migrationBuilder.CreateIndex(
                name: "IX_ope_permiso_renglon_id_renglon",
                schema: "sidapa",
                table: "ope_permiso_renglon",
                column: "id_renglon");

            migrationBuilder.CreateIndex(
                name: "IX_ope_serie_renglon_id_renglon",
                schema: "sidapa",
                table: "ope_serie_renglon",
                column: "id_renglon");

            migrationBuilder.AddForeignKey(
                name: "fk_ope_factura_clave_pais_facturacion",
                schema: "sidapa",
                table: "ope_factura",
                column: "clave_pais_facturacion",
                principalSchema: "sidapa",
                principalTable: "cat_pais",
                principalColumn: "clave_m3",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_ope_factura_clave_pais_facturacion",
                schema: "sidapa",
                table: "ope_factura");

            migrationBuilder.DropTable(
                name: "ope_fila_no_cargada",
                schema: "sidapa");

            migrationBuilder.DropTable(
                name: "ope_identificador_renglon",
                schema: "sidapa");

            migrationBuilder.DropTable(
                name: "ope_permiso_renglon",
                schema: "sidapa");

            migrationBuilder.DropTable(
                name: "ope_serie_renglon",
                schema: "sidapa");

            migrationBuilder.DropIndex(
                name: "IX_ope_factura_clave_pais_facturacion",
                schema: "sidapa",
                table: "ope_factura");

            migrationBuilder.DropColumn(
                name: "aplica_tlc",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.DropColumn(
                name: "descripcion_espanol",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.DropColumn(
                name: "fraccion",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.DropColumn(
                name: "nico",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.DropColumn(
                name: "numero_renglon",
                schema: "sidapa",
                table: "ope_renglon_factura");

            migrationBuilder.DropColumn(
                name: "clave_metodo_valoracion",
                schema: "sidapa",
                table: "ope_factura");

            migrationBuilder.DropColumn(
                name: "clave_pais_facturacion",
                schema: "sidapa",
                table: "ope_factura");

            migrationBuilder.DropColumn(
                name: "embalajes",
                schema: "sidapa",
                table: "ope_factura");

            migrationBuilder.DropColumn(
                name: "fletes",
                schema: "sidapa",
                table: "ope_factura");

            migrationBuilder.DropColumn(
                name: "otros_incrementables",
                schema: "sidapa",
                table: "ope_factura");

            migrationBuilder.DropColumn(
                name: "seguros",
                schema: "sidapa",
                table: "ope_factura");
        }
    }
}
