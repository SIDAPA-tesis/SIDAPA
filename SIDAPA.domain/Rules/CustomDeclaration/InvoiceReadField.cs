namespace SIDAPA.domain.Rules.CustomDeclaration;

// Claves de field_confidence tal como las manda sidapa-reader (contrato POST /invoices/read).
public static class InvoiceReadField
{
    public const string InvoiceNumber = "invoice_number";
    public const string InvoiceDate = "invoice_date";
    public const string Currency = "currency";
    public const string Incoterm = "incoterm";
    public const string Total = "total";
    public const string SupplierName = "supplier.name";
    public const string SupplierTaxId = "supplier.tax_id";
    public const string SupplierAddress = "supplier.address";
    public const string SupplierCountry = "supplier.country";

    public const string PartNumber = "part_number";
    public const string Description = "description";
    public const string Quantity = "quantity";
    public const string Unit = "unit";
    public const string UnitPrice = "unit_price";
    public const string Amount = "amount";
    public const string OriginCountry = "origin_country";

    // Columna de ope_factura (InvoiceChangeRule) y su clave del lector.
    public static readonly IReadOnlyDictionary<string, string> ByHeaderColumn = new Dictionary<string, string>
    {
        ["numero_factura"] = InvoiceNumber,
        ["fecha_factura"] = InvoiceDate,
        ["clave_moneda"] = Currency,
        ["incoterm"] = Incoterm,
        ["valor_moneda"] = Total
    };

    // Columna de ope_renglon_factura (InvoiceChangeRule) y su clave del lector; el peso no se lee.
    public static readonly IReadOnlyDictionary<string, string> ByLineColumn = new Dictionary<string, string>
    {
        ["numero_parte"] = PartNumber,
        ["descripcion"] = Description,
        ["cantidad"] = Quantity,
        ["clave_unidad"] = Unit,
        ["precio_unitario"] = UnitPrice,
        ["importe"] = Amount,
        ["clave_pais_origen"] = OriginCountry
    };
}
