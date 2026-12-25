using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <param name="Faltantes">Obligatorios vacíos por señalar; vacío mientras no se intente confirmar la factura.</param>
public record RenglonFacturaViewModel(
    InvoiceDetailLineDto Linea, InvoiceKey Clave, bool PuedeEditar, bool EnEdicion, IReadOnlySet<string> Faltantes)
{
    public string? Senal(string columna) => Faltantes.Contains(columna) ? "table-danger" : null;
}
