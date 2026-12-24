namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

public record CatalogCodesDto(
    IReadOnlySet<string> Currencies,
    IReadOnlySet<string> Incoterms,
    IReadOnlySet<string> Units,
    IReadOnlySet<string> Countries);
