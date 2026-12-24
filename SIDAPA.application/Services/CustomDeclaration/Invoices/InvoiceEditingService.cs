using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Interface.Core.Persistence;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

public class InvoiceEditingService(
    IInvoiceRepository invoices,
    IReferenciaRepository referencias,
    IInvoiceChangeService invoiceChanges,
    IInvoiceStatusService invoiceStatus,
    IUnitOfWork unitOfWork) : IInvoiceEditingService
{
    public Task<InvoiceLineOptionsDto> GetLineOptionsAsync(CancellationToken ct = default) => invoices.GetLineOptionsAsync(ct);

    public async Task<UpdatedInvoiceLineDto> UpdateLineAsync(UpdateInvoiceLineDto edit, int userId, CancellationToken ct = default)
    {
        edit = edit with
        {
            UnitCode = edit.UnitCode.Trim(),
            OriginCountryCode = Clean(edit.OriginCountryCode),
            // El navegador manda los saltos de línea como CRLF: sin esto, guardar sin tocar nada contaría como cambio.
            Description = Clean(edit.Description)?.ReplaceLineEndings("\n")
        };
        InvoiceLineRule.EnsureValid(edit.Quantity, edit.UnitPrice, edit.Description, edit.WeightKg);
        await EnsureActiveCodesAsync(edit, ct);

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var invoice = await LockForEditAsync(edit.DocumentId, ct);
        var lines = invoice.Lines.OrderBy(line => line.Id).ToList();
        var index = lines.FindIndex(line => line.Id == edit.LineId);
        if (index < 0)
            throw new InvoiceLineNotFoundException();

        var line = lines[index];
        var before = Copy(line);
        var staleWarning = TotalWarning(invoice);

        Apply(edit, line);
        if (InvoiceLineRule.ShouldRecalculateAmount(before, line))
            line.Amount = InvoiceLineRule.AmountOf(edit.Quantity, edit.UnitPrice);

        ForgetConfidenceOfChanges(before, line);
        ReplaceTotalWarning(invoice, staleWarning);

        await invoices.SaveChangesAsync(ct);
        var changed = await invoiceChanges.RecordLineEditAsync(before, line, userId, ct);
        await transaction.CommitAsync(ct);

        return new UpdatedInvoiceLineDto(index + 1, changed, line.Amount,
            InvoiceTotalRule.LinesTotal(lines.Select(l => l.Amount)));
    }

    public async Task<ReferenciaStatusEnum?> ConfirmAsync(int documentId, int userId, CancellationToken ct = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var invoice = await LockForEditAsync(documentId, ct);
        InvoiceConfirmationRule.EnsureCanConfirm([.. invoice.Lines]);

        invoice.IsConfirmed = true;
        await invoices.SaveChangesAsync(ct);
        var status = await invoiceStatus.AdvanceAsync(invoice.ReferenciaId, userId, ct);

        await transaction.CommitAsync(ct);
        return status;
    }

    // El candado va antes de leer: dos Capturadores sobre la misma referencia pasan uno tras otro, y nadie corrige una
    // factura que otro acaba de confirmar.
    private async Task<InvoiceEntity> LockForEditAsync(int documentId, CancellationToken ct)
    {
        var document = await invoices.GetInvoiceDocumentAsync(documentId, ct) ?? throw new InvoiceNotFoundException();
        await referencias.LockStatusAsync(document.ReferenciaId, ct);

        var invoice = await invoices.GetForEditAsync(documentId, ct) ?? throw new InvoiceNotFoundException();
        return invoice.IsConfirmed ? throw new InvoiceAlreadyConfirmedException() : invoice;
    }

    private async Task EnsureActiveCodesAsync(UpdateInvoiceLineDto edit, CancellationToken ct)
    {
        HashSet<string> countries = edit.OriginCountryCode is { } country ? [country] : [];
        var active = await invoices.FilterActiveCodesAsync(
            new CatalogCodesDto(new HashSet<string>(), new HashSet<string>(), new HashSet<string> { edit.UnitCode }, countries), ct);

        if (!active.Units.Contains(edit.UnitCode))
            throw new InvalidInvoiceLineException("Elige una unidad de medida vigente (Apéndice 7).");
        if (!active.Countries.IsSupersetOf(countries))
            throw new InvalidInvoiceLineException("Elige un país de origen vigente (Apéndice 4).");
    }

    private static void Apply(UpdateInvoiceLineDto edit, InvoiceLineEntity line)
    {
        line.Quantity = edit.Quantity;
        line.UnitCode = edit.UnitCode;
        line.UnitPrice = edit.UnitPrice;
        line.Description = edit.Description;
        line.OriginCountryCode = edit.OriginCountryCode;
        line.WeightKg = edit.WeightKg;
    }

    // Lo que ya corrigió una persona deja de ser una lectura dudosa.
    private static void ForgetConfidenceOfChanges(InvoiceLineEntity before, InvoiceLineEntity line)
    {
        foreach (var change in InvoiceChangeRule.LineChanges(before, line))
            if (InvoiceReadField.ByLineColumn.TryGetValue(change.Field, out var readField))
                line.FieldConfidence.Remove(readField);
    }

    private static string? TotalWarning(InvoiceEntity invoice) =>
        InvoiceTotalRule.Warning(invoice.ValueInCurrency, invoice.Lines.Select(line => line.Amount));

    private static void ReplaceTotalWarning(InvoiceEntity invoice, string? stale)
    {
        var warnings = invoice.ReadWarnings.Where(warning => warning != stale).ToList();
        if (TotalWarning(invoice) is { } current)
            warnings.Add(current);
        invoice.ReadWarnings = warnings;
    }

    // Solo lo que compara InvoiceChangeRule y la seguridad del importe, que decide si se recalcula.
    private static InvoiceLineEntity Copy(InvoiceLineEntity line) => new()
    {
        Id = line.Id,
        InvoiceId = line.InvoiceId,
        PartNumber = line.PartNumber,
        Description = line.Description,
        Quantity = line.Quantity,
        UnitCode = line.UnitCode,
        UnitPrice = line.UnitPrice,
        Amount = line.Amount,
        WeightKg = line.WeightKg,
        OriginCountryCode = line.OriginCountryCode,
        FieldConfidence = new Dictionary<string, decimal>(line.FieldConfidence)
    };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
