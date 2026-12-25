namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record InvoiceHeaderOptionsDto(IReadOnlyList<CatalogOptionDto> Currencies, IReadOnlyList<CatalogOptionDto> Incoterms);
