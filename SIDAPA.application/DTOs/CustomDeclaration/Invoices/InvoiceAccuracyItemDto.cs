using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="Accuracy">Vacía si la factura de prueba todavía no se sube o no se ha leído.</param>
public record InvoiceAccuracyItemDto(string FileName, int? DocumentId, InvoiceAccuracy? Accuracy);
