namespace SIDAPA.domain.Entities.CustomDeclaration.Operative;

/// <summary>
/// Tabla <c>ope_permiso_renglon</c>: Permisos de un renglón, como vienen en el layout de Excel. La clave no está validada
/// contra el Apéndice 9: se valida al pasar a la partida del pedimento. (Origen: Layout de facturas)
/// </summary>
public class InvoiceLinePermitEntity
{
    public int Id { get; set; }
    public int InvoiceLineId { get; set; }
    public string Code { get; set; } = null!;
    /// <summary>Firma de descargo.</summary>
    public string? DischargeSignature { get; set; }
    public string? PermitNumber { get; set; }
    public decimal? ValueInUsd { get; set; }
    public decimal? Quantity { get; set; }

    public InvoiceLineEntity InvoiceLine { get; set; } = null!;
}
