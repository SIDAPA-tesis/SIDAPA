namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="ChangedFields">Datos que cambiaron, contando el importe recalculado; 0 si se guardó igual.</param>
public record UpdatedInvoiceLineDto(int Number, int ChangedFields, decimal? Amount, decimal? LinesTotal);
