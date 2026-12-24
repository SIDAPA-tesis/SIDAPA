using System.Globalization;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>
/// HU-06 (SCRUM-75): los renglones de la factura deben sumar su total. sidapa-reader no lo compara: lo hace SIDAPA.
/// </summary>
public static class InvoiceTotalRule
{
    // Con un importe sin leer la suma está incompleta y la diferencia sería falsa; ese renglón ya trae su propio aviso.
    public static decimal? LinesTotal(IEnumerable<decimal?> amounts)
    {
        var read = amounts.ToList();
        return read.Contains(null) ? null : read.Sum();
    }

    public static decimal? Difference(decimal? total, decimal? linesTotal) =>
        total is null || linesTotal is null ? null : Math.Abs(total.Value - linesTotal.Value);

    public static string? Warning(decimal? total, IEnumerable<decimal?> amounts)
    {
        var linesTotal = LinesTotal(amounts);
        var difference = Difference(total, linesTotal);
        return difference is null or 0m
            ? null
            : string.Create(CultureInfo.InvariantCulture,
                $"Los renglones suman {linesTotal:N2} y el total de la factura es {total:N2}: diferencia de {difference:N2}.");
    }
}
