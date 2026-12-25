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
    private static readonly IReadOnlySet<string> NoCodes = new HashSet<string>();

    public Task<InvoiceHeaderOptionsDto> GetHeaderOptionsAsync(CancellationToken ct = default) => invoices.GetHeaderOptionsAsync(ct);

    public Task<InvoiceLineOptionsDto> GetLineOptionsAsync(CancellationToken ct = default) => invoices.GetLineOptionsAsync(ct);

    public async Task<int> UpdateHeaderAsync(UpdateInvoiceHeaderDto edit, int userId, CancellationToken ct = default)
    {
        edit = edit with
        {
            InvoiceNumber = Clean(edit.InvoiceNumber),
            CurrencyCode = Clean(edit.CurrencyCode),
            IncotermCode = Clean(edit.IncotermCode)
        };
        InvoiceHeaderRule.EnsureValid(edit.InvoiceNumber, edit.Total);
        await EnsureActiveCodesAsync(edit, ct);

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var invoice = await LockForEditAsync(edit.DocumentId, ct);
        var before = Copy(invoice);
        var staleWarning = TotalWarning(invoice);

        Apply(edit, invoice);

        var changes = InvoiceChangeRule.HeaderChanges(before, invoice);
        ForgetConfidence(invoice.FieldConfidence, changes, InvoiceReadField.ByHeaderColumn);
        invoice.ReadWarnings = InvoiceReadWarningRule.WithoutResolved(invoice.ReadWarnings, changes);
        ReplaceTotalWarning(invoice, staleWarning);

        await invoices.SaveChangesAsync(ct);
        var changed = await invoiceChanges.RecordHeaderEditAsync(before, invoice, userId, ct);
        await transaction.CommitAsync(ct);
        return changed;
    }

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

        ForgetConfidence(line.FieldConfidence, InvoiceChangeRule.LineChanges(before, line), InvoiceReadField.ByLineColumn);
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
        InvoiceConfirmationRule.EnsureCanConfirm(invoice);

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

    private async Task EnsureActiveCodesAsync(UpdateInvoiceHeaderDto edit, CancellationToken ct)
    {
        var (currencies, incoterms) = (CodeSet(edit.CurrencyCode), CodeSet(edit.IncotermCode));
        var active = await invoices.FilterActiveCodesAsync(new CatalogCodesDto(currencies, incoterms, NoCodes, NoCodes), ct);

        if (!active.Currencies.IsSupersetOf(currencies))
            throw new InvalidInvoiceHeaderException("Elige una moneda vigente (Apéndice 5).");
        if (!active.Incoterms.IsSupersetOf(incoterms))
            throw new InvalidInvoiceHeaderException("Elige un incoterm vigente (Apéndice 14).");
    }

    private async Task EnsureActiveCodesAsync(UpdateInvoiceLineDto edit, CancellationToken ct)
    {
        var countries = CodeSet(edit.OriginCountryCode);
        var active = await invoices.FilterActiveCodesAsync(
            new CatalogCodesDto(NoCodes, NoCodes, new HashSet<string> { edit.UnitCode }, countries), ct);

        if (!active.Units.Contains(edit.UnitCode))
            throw new InvalidInvoiceLineException("Elige una unidad de medida vigente (Apéndice 7).");
        if (!active.Countries.IsSupersetOf(countries))
            throw new InvalidInvoiceLineException("Elige un país de origen vigente (Apéndice 4).");
    }

    private static void Apply(UpdateInvoiceHeaderDto edit, InvoiceEntity invoice)
    {
        invoice.InvoiceNumber = edit.InvoiceNumber;
        invoice.InvoiceDate = edit.InvoiceDate;
        invoice.CurrencyCode = edit.CurrencyCode;
        invoice.IncotermCode = edit.IncotermCode;
        invoice.ValueInCurrency = edit.Total;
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
    private static void ForgetConfidence(Dictionary<string, decimal> confidence, IEnumerable<FieldChange> changes,
        IReadOnlyDictionary<string, string> readFieldByColumn)
    {
        foreach (var change in changes)
            if (readFieldByColumn.TryGetValue(change.Field, out var readField))
                confidence.Remove(readField);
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

    // Solo lo que compara InvoiceChangeRule.
    private static InvoiceEntity Copy(InvoiceEntity invoice) => new()
    {
        Id = invoice.Id,
        InvoiceNumber = invoice.InvoiceNumber,
        InvoiceDate = invoice.InvoiceDate,
        CurrencyCode = invoice.CurrencyCode,
        IncotermCode = invoice.IncotermCode,
        ValueInCurrency = invoice.ValueInCurrency
    };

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

    private static HashSet<string> CodeSet(string? code) => code is null ? [] : [code];

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
