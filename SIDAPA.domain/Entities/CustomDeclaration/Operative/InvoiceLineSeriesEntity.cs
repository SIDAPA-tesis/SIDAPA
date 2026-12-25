namespace SIDAPA.domain.Entities.CustomDeclaration.Operative;

/// <summary>
/// Tabla <c>ope_serie_renglon</c>: Marca, modelo y número de serie de la mercancía de un renglón. (Origen: Layout de facturas)
/// </summary>
public class InvoiceLineSeriesEntity
{
    public int Id { get; set; }
    public int InvoiceLineId { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string? Submodel { get; set; }
    public string? SerialNumber { get; set; }

    public InvoiceLineEntity InvoiceLine { get; set; } = null!;
}
