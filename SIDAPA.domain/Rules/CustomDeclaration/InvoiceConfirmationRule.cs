using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Exceptions.CustomDeclaration;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <param name="LineNumber">Renglón desde 1, como se ve en pantalla.</param>
/// <param name="Field">Columna en la BD, igual que en <see cref="InvoiceChangeRule"/>.</param>
public sealed record MissingLineField(int LineNumber, string Field);

/// <summary>
/// HU-07 (SCRUM-78): no se confirma una factura con un dato obligatorio vacío. Los datos generales no bloquean mientras
/// no se puedan corregir en pantalla: un CFDI en pesos se queda sin moneda (MXN contra MXP del Apéndice 5).
/// </summary>
public static class InvoiceConfirmationRule
{
    public static IReadOnlyList<MissingLineField> MissingFields(IEnumerable<InvoiceLineEntity> lines) =>
        lines.OrderBy(line => line.Id).SelectMany((line, index) => MissingFields(line, index + 1)).ToList();

    public static void EnsureCanConfirm(IReadOnlyCollection<InvoiceLineEntity> lines)
    {
        if (lines.Count == 0)
            throw new InvoiceIncompleteException("la factura no tiene renglones");

        var missing = MissingFields(lines);
        if (missing.Count > 0)
            throw new InvoiceIncompleteException(missing.Count == 1
                ? "falta 1 dato obligatorio"
                : $"faltan {missing.Count} datos obligatorios");
    }

    private static IEnumerable<MissingLineField> MissingFields(InvoiceLineEntity line, int number)
    {
        if (line.Quantity is null)
            yield return new MissingLineField(number, "cantidad");
        if (string.IsNullOrWhiteSpace(line.UnitCode))
            yield return new MissingLineField(number, "clave_unidad");
        if (line.UnitPrice is null)
            yield return new MissingLineField(number, "precio_unitario");
    }
}
