using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIDAPA.infraestructure.Migrations
{
    /// <inheritdoc />
    public partial class SeedInvoiceCatalogs : Migration
    {
        // SQL en lugar del InsertData generado: si las claves ya se cargaron a mano, InsertData truena por llave
        // duplicada y la aplicación no arranca.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO sidapa.cat_incoterm (clave, descripcion, grupo, vigente, fecha_actualizacion)
                VALUES
                    ('CFR', 'Coste y flete (puerto de destino convenido).', 'C', true, '2026-05-20'),
                    ('CIF', 'Coste, seguro y flete (puerto de destino convenido).', 'C', true, '2026-05-20'),
                    ('CIP', 'Transporte y seguro pagados hasta (lugar de destino convenido).', 'C', true, '2026-05-20'),
                    ('CPT', 'Transporte pagado hasta (el lugar de destino convenido).', 'C', true, '2026-05-20'),
                    ('DAP', 'Entregada en lugar.', 'D', true, '2026-05-20'),
                    ('DDP', 'Entregada derechos pagados (lugar de destino convenido).', 'D', true, '2026-05-20'),
                    ('DPU', 'Entregada y descargada en el lugar acordado.', 'D', true, '2026-05-20'),
                    ('EXW', 'En fabrica (lugar convenido).', 'E', true, '2026-05-20'),
                    ('FAS', 'Franco al costado del buque (puerto de carga convenido).', 'F', true, '2026-05-20'),
                    ('FCA', 'Franco transportista (lugar designado).', 'F', true, '2026-05-20'),
                    ('FOB', 'Franco a bordo (puerto de carga convenido).', 'F', true, '2026-05-20')
                ON CONFLICT DO NOTHING;
                """);

            migrationBuilder.Sql("""
                INSERT INTO sidapa.cat_moneda (clave, vigente, nombre, fecha_actualizacion)
                VALUES
                    ('EUR', true, 'Euro', '2026-05-20'),
                    ('MXP', true, 'Peso', '2026-05-20'),
                    ('USD', true, 'Dólar', '2026-05-20')
                ON CONFLICT DO NOTHING;
                """);

            migrationBuilder.Sql("""
                INSERT INTO sidapa.cat_pais (clave_m3, clave_fiii, vigente, nombre, fecha_actualizacion)
                VALUES
                    ('FRA', 'H5', true, 'Francia (República Francesa)', '2026-05-20'),
                    ('MEX', 'N3', true, 'México (Estados Unidos Mexicanos)', '2026-05-20'),
                    ('USA', 'G8', true, 'Estados Unidos de América', '2026-05-20')
                ON CONFLICT DO NOTHING;
                """);

            migrationBuilder.Sql("""
                INSERT INTO sidapa.cat_unidad_medida (clave, descripcion, vigente, fecha_actualizacion)
                VALUES
                    ('1', 'Kilo', true, '2026-05-20'),
                    ('10', 'Kilowatt', true, '2026-05-20'),
                    ('11', 'Millar', true, '2026-05-20'),
                    ('12', 'Juego', true, '2026-05-20'),
                    ('13', 'Kilowatt/Hora', true, '2026-05-20'),
                    ('14', 'Tonelada', true, '2026-05-20'),
                    ('15', 'Barril', true, '2026-05-20'),
                    ('16', 'Gramo neto', true, '2026-05-20'),
                    ('17', 'Decenas', true, '2026-05-20'),
                    ('18', 'Cientos', true, '2026-05-20'),
                    ('19', 'Docenas', true, '2026-05-20'),
                    ('2', 'Gramo', true, '2026-05-20'),
                    ('20', 'Caja', true, '2026-05-20'),
                    ('21', 'Botella', true, '2026-05-20'),
                    ('22', 'Carat', true, '2026-05-20'),
                    ('3', 'Metro lineal', true, '2026-05-20'),
                    ('4', 'Metro cuadrado', true, '2026-05-20'),
                    ('5', 'Metro cúbico', true, '2026-05-20'),
                    ('6', 'Pieza', true, '2026-05-20'),
                    ('7', 'Cabeza', true, '2026-05-20'),
                    ('8', 'Litro', true, '2026-05-20'),
                    ('9', 'Par', true, '2026-05-20')
                ON CONFLICT DO NOTHING;
                """);
        }

        // No se borran: pueden existir desde antes de esta migración o estar en uso por una factura.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
