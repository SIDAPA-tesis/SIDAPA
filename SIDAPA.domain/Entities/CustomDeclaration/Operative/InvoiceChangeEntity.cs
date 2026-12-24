using SIDAPA.domain.Entities.Core.Operative;

namespace SIDAPA.domain.Entities.CustomDeclaration.Operative;

/// <summary>
/// Tabla <c>ope_cambio_factura</c>: Cada dato de una factura leída que corrigió el Capturador, con su valor antes y
/// después (HU-07, SCRUM-79). (Origen: Sistema)
/// </summary>
public class InvoiceChangeEntity
{
    /// <summary>Identificador.</summary>
    public int Id { get; set; }
    /// <summary>Factura.</summary>
    public int InvoiceId { get; set; }
    /// <summary>Renglón corregido; vacío si el cambio es de los datos generales de la factura.</summary>
    public int? InvoiceLineId { get; set; }
    /// <summary>Dato que cambió (nombre de la columna, p. ej. precio_unitario).</summary>
    public string Field { get; set; } = null!;
    /// <summary>Valor antes del cambio.</summary>
    public string? OldValue { get; set; }
    /// <summary>Valor después del cambio.</summary>
    public string? NewValue { get; set; }
    /// <summary>Quién hizo el cambio.</summary>
    public int ChangedByUserId { get; set; }
    /// <summary>Cuándo se hizo.</summary>
    public DateTime ChangedAt { get; set; }

    public InvoiceEntity Invoice { get; set; } = null!;
    public InvoiceLineEntity? InvoiceLine { get; set; }
    public UserEntity ChangedByUser { get; set; } = null!;
}
