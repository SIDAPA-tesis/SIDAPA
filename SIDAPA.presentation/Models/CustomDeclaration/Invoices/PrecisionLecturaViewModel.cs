using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

public record PrecisionLecturaViewModel(IReadOnlyList<FilaPrecisionViewModel> Facturas)
{
    public int Correctos => Facturas.Sum(f => f.Correctos);
    public int Evaluados => Facturas.Sum(f => f.Evaluados);
    public int Leidas => Facturas.Count(f => f.Leida);
    public decimal? Porcentaje => InvoiceAccuracyRule.Percentage(Correctos, Evaluados);

    public static PrecisionLecturaViewModel Desde(IReadOnlyList<InvoiceAccuracyItemDto> facturas) =>
        new(facturas.Select(FilaPrecisionViewModel.Desde).ToList());
}
