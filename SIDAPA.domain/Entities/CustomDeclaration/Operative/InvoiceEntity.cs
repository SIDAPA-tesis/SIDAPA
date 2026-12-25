using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;

namespace SIDAPA.domain.Entities.CustomDeclaration.Operative;

/// <summary>
/// Tabla <c>ope_factura</c>: Factura comercial leída. (Origen: Sistema)
/// </summary>
public class InvoiceEntity
{
    /// <summary>Identificador.</summary>
    public int Id { get; set; }
    /// <summary>Referencia.</summary>
    public int ReferenciaId { get; set; }
    /// <summary>Archivo del que se leyó.</summary>
    public int? DocumentId { get; set; }
    /// <summary>Proveedor.</summary>
    public int? SupplierId { get; set; }
    /// <summary>Número de factura (o CFDI/acuse de valor COVE).</summary>
    public string? InvoiceNumber { get; set; }
    /// <summary>Fecha.</summary>
    public DateOnly? InvoiceDate { get; set; }
    /// <summary>Moneda.</summary>
    public string? CurrencyCode { get; set; }
    /// <summary>Término de facturación.</summary>
    public string? IncotermCode { get; set; }
    /// <summary>Valor total en la moneda de la factura.</summary>
    public decimal? ValueInCurrency { get; set; }
    /// <summary>Factor de equivalencia a dólares.</summary>
    public decimal? CurrencyFactor { get; set; }
    /// <summary>Valor en dólares.</summary>
    public decimal? ValueInUsd { get; set; }
    /// <summary>Fletes, seguros, embalajes y otros incrementables; solo los trae el layout de Excel.</summary>
    public decimal? Freight { get; set; }
    public decimal? Insurance { get; set; }
    public decimal? Packaging { get; set; }
    public decimal? OtherIncrementables { get; set; }
    /// <summary>Método de valoración como viene en el layout; se valida contra el Apéndice 11 al armar el pedimento.</summary>
    public string? ValuationMethodCode { get; set; }
    /// <summary>País de facturación.</summary>
    public string? BillingCountryCode { get; set; }
    /// <summary>XML, OCR, Layout (PDF con texto) o Excel (layout de facturas).</summary>
    public string ReadSource { get; set; } = null!;
    /// <summary>Revisada por el Capturador.</summary>
    public bool IsConfirmed { get; set; }
    /// <summary>Avisos de la lectura automática para el Capturador (datos no encontrados, diferencia contra el total).</summary>
    public List<string> ReadWarnings { get; set; } = [];
    /// <summary>% de seguridad de lectura por dato, con las claves de <see cref="Rules.CustomDeclaration.InvoiceReadField"/>.</summary>
    public Dictionary<string, decimal> FieldConfidence { get; set; } = [];

    public ReferenciaEntity Referencia { get; set; } = null!;
    public DocumentEntity? Document { get; set; }
    public SupplierEntity? Supplier { get; set; }
    public CurrencyEntity? Currency { get; set; }
    public IncotermEntity? Incoterm { get; set; }
    public CountryEntity? BillingCountry { get; set; }

    public ICollection<InvoiceLineEntity> Lines { get; set; } = [];
}
