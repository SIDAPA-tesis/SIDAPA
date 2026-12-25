using System.Globalization;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>Un dato que cambió: su nombre y su valor antes y después, ya como texto.</summary>
public sealed record FieldChange(string Field, string? OldValue, string? NewValue);

/// <summary>
/// HU-07 (SCRUM-79): qué datos de una factura leída cambió el Capturador. Solo se comparan los datos que se pueden
/// corregir en pantalla; el nombre de cada dato es el de su columna en la BD, para ubicarlo sin ambigüedad.
/// </summary>
public static class InvoiceChangeRule
{
    /// <summary>Largo de las columnas valor_anterior y valor_nuevo de ope_cambio_factura.</summary>
    public const int MaxValueLength = 300;

    public static IReadOnlyList<FieldChange> HeaderChanges(InvoiceEntity before, InvoiceEntity after) => Changes(
        Compare("numero_factura", before.InvoiceNumber, after.InvoiceNumber),
        Compare("fecha_factura", before.InvoiceDate, after.InvoiceDate),
        Compare("clave_moneda", before.CurrencyCode, after.CurrencyCode),
        Compare("incoterm", before.IncotermCode, after.IncotermCode),
        Compare("valor_moneda", before.ValueInCurrency, after.ValueInCurrency));

    public static IReadOnlyList<FieldChange> LineChanges(InvoiceLineEntity before, InvoiceLineEntity after) => Changes(
        Compare("numero_parte", before.PartNumber, after.PartNumber),
        Compare("descripcion", before.Description, after.Description),
        Compare("cantidad", before.Quantity, after.Quantity),
        Compare("clave_unidad", before.UnitCode, after.UnitCode),
        Compare("precio_unitario", before.UnitPrice, after.UnitPrice),
        Compare("importe", before.Amount, after.Amount),
        Compare("clave_pais_origen", before.OriginCountryCode, after.OriginCountryCode),
        Compare("peso", before.WeightKg, after.WeightKg));

    private static IReadOnlyList<FieldChange> Changes(params FieldChange?[] compared) =>
        compared.OfType<FieldChange>().ToList();

    private static FieldChange? Compare(string field, string? before, string? after) =>
        string.Equals(before, after, StringComparison.Ordinal) ? null : new FieldChange(field, Fit(before), Fit(after));

    // Se compara el número, no el texto: 10.5 y 10.50 son el mismo precio y no deben quedar como cambio.
    // Los datos pueden venir vacíos (el lector no los encontró): vacío queda como null en el registro.
    private static FieldChange? Compare(string field, decimal? before, decimal? after) =>
        before == after ? null : new FieldChange(field, Format(before), Format(after));

    private static FieldChange? Compare(string field, DateOnly? before, DateOnly? after) =>
        before == after ? null : new FieldChange(field, Format(before), Format(after));

    private static string? Format(decimal? value) => value?.ToString("0.#####", CultureInfo.InvariantCulture);

    private static string? Format(DateOnly? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? Fit(string? value) =>
        value is null || value.Length <= MaxValueLength ? value : value[..MaxValueLength];
}
