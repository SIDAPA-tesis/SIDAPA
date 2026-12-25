namespace SIDAPA.application.DTOs.TaxScan;

public record LayoutPermitDto(string Clave, string? Signature, string? PermitNumber, decimal? ValueUsd, decimal? Quantity);
