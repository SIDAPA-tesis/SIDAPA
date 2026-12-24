using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <param name="LineNumber">Renglón (desde 1); vacío si es de los datos generales o del proveedor.</param>
public sealed record FieldMismatch(int? LineNumber, string Field, string? Expected, string? Read);

public sealed record InvoiceAccuracy(int EvaluatedFields, IReadOnlyList<FieldMismatch> Mismatches)
{
    public int CorrectFields => EvaluatedFields - Mismatches.Count;
}

/// <summary>
/// SCRUM-75: qué campos de una factura de prueba se leyeron bien. Un campo vacío en ambos lados no cuenta (un CFDI no
/// trae país de origen): sumarlo como acierto inflaría el porcentaje.
/// </summary>
public static class InvoiceAccuracyRule
{
    public static InvoiceAccuracy Evaluate(InvoiceEntity expected, InvoiceEntity read)
    {
        var parts = new List<InvoiceAccuracy>
        {
            Compare(null, expected, read, new InvoiceEntity(), InvoiceChangeRule.HeaderChanges),
            Compare(null, expected.Supplier ?? new(), read.Supplier ?? new(), new SupplierEntity(), SupplierChanges)
        };

        // Por posición: el lector guarda los renglones en el orden de la factura, y el id respeta ese orden.
        var expectedLines = expected.Lines.OrderBy(line => line.Id).ToList();
        var readLines = read.Lines.OrderBy(line => line.Id).ToList();
        for (var i = 0; i < Math.Max(expectedLines.Count, readLines.Count); i++)
            parts.Add(Compare(i + 1, expectedLines.ElementAtOrDefault(i) ?? new(), readLines.ElementAtOrDefault(i) ?? new(),
                new InvoiceLineEntity(), InvoiceChangeRule.LineChanges));

        return new InvoiceAccuracy(parts.Sum(part => part.EvaluatedFields), parts.SelectMany(part => part.Mismatches).ToList());
    }

    /// <summary>Truncado a un decimal: 99.96 no se muestra como 100.0 si quedó un campo mal.</summary>
    public static decimal? Percentage(int correctFields, int evaluatedFields) =>
        evaluatedFields == 0 ? null : Math.Floor(correctFields * 1000m / evaluatedFields) / 10m;

    private static InvoiceAccuracy Compare<T>(int? lineNumber, T expected, T read, T empty,
        Func<T, T, IReadOnlyList<FieldChange>> changes)
    {
        // Lo que cambia contra una entidad vacía son justo los campos con valor.
        var withValue = changes(empty, expected).Concat(changes(empty, read)).Select(change => change.Field).Distinct().Count();
        var mismatches = changes(expected, read)
            .Select(change => new FieldMismatch(lineNumber, change.Field, change.OldValue, change.NewValue))
            .ToList();
        return new InvoiceAccuracy(withValue, mismatches);
    }

    private static IReadOnlyList<FieldChange> SupplierChanges(SupplierEntity expected, SupplierEntity read) =>
        new FieldChange[]
        {
            new("proveedor_nombre", expected.Name, read.Name),
            new("proveedor_id_fiscal", expected.TaxId, read.TaxId),
            new("proveedor_domicilio", expected.Address, read.Address),
            new("proveedor_clave_pais", expected.CountryCode, read.CountryCode)
        }.Where(change => !string.Equals(change.OldValue, change.NewValue, StringComparison.Ordinal)).ToList();
}
