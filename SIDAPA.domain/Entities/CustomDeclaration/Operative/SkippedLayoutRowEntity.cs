using SIDAPA.domain.Entities.Core.Operative;

namespace SIDAPA.domain.Entities.CustomDeclaration.Operative;

/// <summary>
/// Tabla <c>ope_fila_no_cargada</c>: Filas del layout de Excel que no se cargaron, con su motivo (HU-08). (Origen: Sistema)
/// </summary>
public class SkippedLayoutRowEntity
{
    public int Id { get; set; }
    /// <summary>Archivo del layout.</summary>
    public int DocumentId { get; set; }
    public string Sheet { get; set; } = null!;
    /// <summary>Número de fila como se ve en Excel.</summary>
    public int RowNumber { get; set; }
    /// <summary>Lo que traía la fila, si traía algo.</summary>
    public string? InvoiceNumber { get; set; }
    /// <summary>Lo que traía la columna LN; es texto porque puede no ser un número.</summary>
    public string? LineNumber { get; set; }
    public string Reason { get; set; } = null!;

    public DocumentEntity Document { get; set; } = null!;
}
