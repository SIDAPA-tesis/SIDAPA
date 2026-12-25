namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record InvoiceLinePermitDto(
    string Code, string? DischargeSignature, string? PermitNumber, decimal? ValueInUsd, decimal? Quantity);
