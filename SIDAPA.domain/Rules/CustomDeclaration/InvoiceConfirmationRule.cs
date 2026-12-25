using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Exceptions.CustomDeclaration;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <param name="LineNumber">Renglón desde 1, como se ve en pantalla; vacío si es de los datos generales.</param>
/// <param name="Field">Columna en la BD, igual que en <see cref="InvoiceChangeRule"/>.</param>
public sealed record MissingInvoiceField(int? LineNumber, string Field);

/// <summary>
/// HU-07 (SCRUM-80): no se confirma una factura con un dato obligatorio vacío. Los datos generales son los que el Anexo 22
/// pide de cada factura en el pedimento. El proveedor no bloquea mientras no se pueda corregir en pantalla.
/// </summary>
public static class InvoiceConfirmationRule
{
    public static IReadOnlyList<MissingInvoiceField> MissingFields(InvoiceEntity invoice) =>
    [
        .. MissingHeaderFields(invoice),
        .. invoice.Lines.OrderBy(line => line.Id).SelectMany((line, index) => MissingLineFields(line, index + 1))
    ];

    public static void EnsureCanConfirm(InvoiceEntity invoice)
    {
        if (invoice.Lines.Count == 0)
            throw new InvoiceIncompleteException("la factura no tiene renglones");

        var missing = MissingFields(invoice);
        if (missing.Count > 0)
            throw new InvoiceIncompleteException(missing.Count == 1
                ? "falta 1 dato obligatorio"
                : $"faltan {missing.Count} datos obligatorios");
    }

    private static IEnumerable<MissingInvoiceField> MissingHeaderFields(InvoiceEntity invoice)
    {
        if (string.IsNullOrWhiteSpace(invoice.InvoiceNumber))
            yield return new MissingInvoiceField(null, "numero_factura");
        if (invoice.InvoiceDate is null)
            yield return new MissingInvoiceField(null, "fecha_factura");
        if (string.IsNullOrWhiteSpace(invoice.CurrencyCode))
            yield return new MissingInvoiceField(null, "clave_moneda");
        if (string.IsNullOrWhiteSpace(invoice.IncotermCode))
            yield return new MissingInvoiceField(null, "incoterm");
        if (invoice.ValueInCurrency is null)
            yield return new MissingInvoiceField(null, "valor_moneda");
    }

    private static IEnumerable<MissingInvoiceField> MissingLineFields(InvoiceLineEntity line, int number)
    {
        if (line.Quantity is null)
            yield return new MissingInvoiceField(number, "cantidad");
        if (string.IsNullOrWhiteSpace(line.UnitCode))
            yield return new MissingInvoiceField(number, "clave_unidad");
        if (line.UnitPrice is null)
            yield return new MissingInvoiceField(number, "precio_unitario");
        // El importe se calcula al guardar el renglón: solo se pide aparte si ya están los datos con que se calcula.
        if (line is { Quantity: not null, UnitPrice: not null, Amount: null })
            yield return new MissingInvoiceField(number, "importe");
    }
}
