namespace SIDAPA.domain.Entities.CustomDeclaration.Operative;

/// <summary>
/// Tabla <c>ope_identificador_renglon</c>: Identificadores de un renglón, como vienen en el layout de Excel. La clave no
/// está validada contra el Apéndice 8: se valida al pasar a la partida del pedimento. (Origen: Layout de facturas)
/// </summary>
public class InvoiceLineIdentificadorEntity
{
    public int Id { get; set; }
    public int InvoiceLineId { get; set; }
    public string Code { get; set; } = null!;
    public string? Complement1 { get; set; }
    public string? Complement2 { get; set; }
    public string? Complement3 { get; set; }

    public InvoiceLineEntity InvoiceLine { get; set; } = null!;
}
