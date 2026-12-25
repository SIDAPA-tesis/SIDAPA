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
    /// <summary>Número de renglón (LN) del layout de Excel; los demás lectores no lo mandan.</summary>
    public int? LineNumber { get; set; }
    /// <summary>Número de parte.</summary>
    public string? PartNumber { get; set; }
    /// <summary>Descripción en la factura.</summary>
    public string? Description { get; set; }
    /// <summary>Descripción en español del layout, para el pedimento.</summary>
    public string? DescriptionEs { get; set; }
    /// <summary>Fracción arancelaria propuesta por el layout, sin validar contra la tarifa.</summary>
    public string? Fraccion { get; set; }
    public string? Nico { get; set; }
    /// <summary>Si aplica trato preferencial por tratado (columna TLC del layout).</summary>
    public bool? AppliesTradeAgreement { get; set; }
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

    public ICollection<InvoiceLineIdentificadorEntity> Identificadores { get; set; } = [];
    public ICollection<InvoiceLinePermitEntity> Permits { get; set; } = [];
    public ICollection<InvoiceLineSeriesEntity> Series { get; set; } = [];
}
