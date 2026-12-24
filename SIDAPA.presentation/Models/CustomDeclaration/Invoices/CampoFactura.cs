namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Texto en pantalla de los campos que nombran <c>InvoiceChangeRule</c> e <c>InvoiceAccuracyRule</c>.</summary>
public static class CampoFactura
{
    private static readonly Dictionary<string, string> Etiquetas = new()
    {
        ["numero_factura"] = "Número de factura",
        ["fecha_factura"] = "Fecha",
        ["clave_moneda"] = "Moneda",
        ["incoterm"] = "Incoterm",
        ["valor_moneda"] = "Total",
        ["proveedor_nombre"] = "Nombre del proveedor",
        ["proveedor_id_fiscal"] = "Identificación fiscal del proveedor",
        ["proveedor_domicilio"] = "Domicilio del proveedor",
        ["proveedor_clave_pais"] = "País del proveedor",
        ["numero_parte"] = "Número de parte",
        ["descripcion"] = "Descripción",
        ["cantidad"] = "Cantidad",
        ["clave_unidad"] = "Unidad",
        ["precio_unitario"] = "Precio unitario",
        ["importe"] = "Importe",
        ["clave_pais_origen"] = "País de origen",
        ["peso"] = "Peso (kg)",
    };

    public static string Etiqueta(string campo) => Etiquetas.GetValueOrDefault(campo, campo);
}
