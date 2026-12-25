using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;

namespace SIDAPA.domain.Entities.CustomDeclaration.Operative;

/// <summary>
/// Tabla <c>ope_renglon_factura</c>: Productos de cada factura. (Origen: Sistema)
/// </summary>
public class InvoiceLineEntity
{
    /// <summary>Identificador.</summary>
    public int Id { get; set; }
    /// <summary>Factura.</summary>
    public int InvoiceId { get; set; }
    /// <summary>Número de parte.</summary>
    public string? PartNumber { get; set; }
    /// <summary>Descripción en la factura.</summary>
    public string? Description { get; set; }
    /// <summary>Cantidad comercial.</summary>
    public decimal? Quantity { get; set; }
    /// <summary>Unidad comercial.</summary>
    public string? UnitCode { get; set; }
    /// <summary>Precio unitario.</summary>
    public decimal? UnitPrice { get; set; }
    /// <summary>Importe.</summary>
    public decimal? Amount { get; set; }
    /// <summary>Peso en kg; lo captura el Capturador, el lector no lo manda.</summary>
    public decimal? WeightKg { get; set; }
    /// <summary>País de origen.</summary>
    public string? OriginCountryCode { get; set; }
    /// <summary>Porcentaje de seguridad de la lectura.</summary>
    public decimal? Confidence { get; set; }
    /// <summary>% de seguridad de lectura por dato, con las claves de <see cref="Rules.CustomDeclaration.InvoiceReadField"/>.</summary>
    public Dictionary<string, decimal> FieldConfidence { get; set; } = [];
    /// <summary>Producto del catálogo de partes.</summary>
    public int? ProductId { get; set; }

    public InvoiceEntity Invoice { get; set; } = null!;
    public UnitOfMeasureEntity? Unit { get; set; }
    public CountryEntity? OriginCountry { get; set; }
    public ProductEntity? Product { get; set; }
}
