namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <summary>Un renglón del historial de cambios de una factura (SCRUM-79).</summary>
public record InvoiceChangeDto(
    int Id,
    int InvoiceId,
    int? InvoiceLineId,
    string Field,
    string? OldValue,
    string? NewValue,
    int ChangedByUserId,
    string ChangedByUserName,
    DateTime ChangedAt);
