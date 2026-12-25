namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record InvoiceLineOptionsDto(IReadOnlyList<CatalogOptionDto> Units, IReadOnlyList<CatalogOptionDto> Countries);
