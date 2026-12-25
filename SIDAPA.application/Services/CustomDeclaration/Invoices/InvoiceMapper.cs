using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.application.Services.CustomDeclaration.Invoices;

/// <summary>
/// Lo común al convertir una lectura en entidades. Un código que no está vigente en su catálogo o un texto más largo que
/// su columna no se pierde en silencio: queda un aviso para el Capturador.
/// </summary>
internal abstract class InvoiceMapper(CatalogCodesDto activeCodes)
{
    protected const string CurrencyCatalog = "catálogo de monedas (Apéndice 5)";
    protected const string IncotermCatalog = "catálogo de incoterms (Apéndice 14)";
    protected const string UnitCatalog = "catálogo de unidades de medida (Apéndice 7)";
    protected const string CountryCatalog = "catálogo de países (Apéndice 4)";

    private readonly List<string> _warnings = [];
    private readonly Dictionary<string, List<int>> _lineNumbersByWarning = [];

    protected CatalogCodesDto ActiveCodes { get; } = activeCodes;

    protected IEnumerable<string> Warnings =>
        _warnings.Concat(_lineNumbersByWarning.Select(pair => $"{pair.Key} Renglones: {string.Join(", ", pair.Value)}."));

    protected string? Fit(string? value, int maxLength, string label, int? lineNumber = null)
    {
        var text = Clean(value);
        if (text is null || text.Length <= maxLength)
            return text;

        Warn($"Se recortó {label} a {maxLength} caracteres.", lineNumber);
        return text[..maxLength];
    }

    protected string? Active(string? value, IReadOnlySet<string> active, string label, string catalog, int? lineNumber = null)
    {
        var code = Clean(value);
        if (code is null || active.Contains(code))
            return code;

        Warn($"No se guardó {label} «{code}»: no está vigente en el {catalog}.", lineNumber);
        return null;
    }

    protected void Warn(string warning, int? lineNumber = null)
    {
        if (lineNumber is null)
        {
            _warnings.Add(warning);
            return;
        }

        if (!_lineNumbersByWarning.TryGetValue(warning, out var lineNumbers))
            _lineNumbersByWarning[warning] = lineNumbers = [];
        lineNumbers.Add(lineNumber.Value);
    }

    protected static string? UnitCodeOf(string? unit) =>
        Clean(unit) is { } code ? InvoiceReadingRule.NormalizeUnitCode(code) : null;

    protected static HashSet<string> CodesOf(IEnumerable<string?> values) => values.Select(Clean).OfType<string>().ToHashSet();

    protected static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
