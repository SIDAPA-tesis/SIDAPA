using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <param name="Faltantes">Obligatorios vacíos por señalar; vacío mientras no se intente confirmar la factura.</param>
public record RenglonFacturaViewModel(
    InvoiceDetailLineDto Linea, InvoiceKey Clave, bool PuedeEditar, bool EnEdicion, IReadOnlySet<string> Faltantes)
{
    public DatosUnidosViewModel? Unidos { get; } = DatosUnidosViewModel.De(Linea);

    // Solo si difiere del número de la pantalla: casi siempre son el mismo.
    public int? LnDelLayout => Linea.LayoutLineNumber == Linea.Number ? null : Linea.LayoutLineNumber;

    public string? Senal(string columna) => Faltantes.Contains(columna) ? "table-danger" : null;
}
