using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

public record FilaPrecisionViewModel(
    string Archivo,
    int? DocumentoId,
    int Correctos,
    int Evaluados,
    decimal? Porcentaje,
    IReadOnlyList<FieldMismatch> Errores)
{
    public bool Leida => DocumentoId is not null;

    public static FilaPrecisionViewModel Desde(InvoiceAccuracyItemDto item)
    {
        var correctos = item.Accuracy?.CorrectFields ?? 0;
        var evaluados = item.Accuracy?.EvaluatedFields ?? 0;
        return new FilaPrecisionViewModel(item.FileName, item.DocumentId, correctos, evaluados,
            InvoiceAccuracyRule.Percentage(correctos, evaluados), item.Accuracy?.Mismatches ?? []);
    }
}
