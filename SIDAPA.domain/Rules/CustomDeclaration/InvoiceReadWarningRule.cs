namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>
/// HU-07 (SCRUM-80): avisos de lectura que dejan de aplicar cuando el Capturador completa un dato general. Los de los
/// renglones no se quitan: cada uno junta varios renglones en un solo texto.
/// </summary>
public static class InvoiceReadWarningRule
{
    // Cómo nombran cada dato sidapa-reader (app/invoice_checks.py) y ReadInvoiceMapper. Si el lector cambia su texto,
    // el aviso se queda a la vista; nunca se quita uno de otro dato.
    private static readonly IReadOnlyDictionary<string, string> LabelByHeaderColumn = new Dictionary<string, string>
    {
        ["numero_factura"] = "el número de factura",
        ["fecha_factura"] = "la fecha de la factura",
        ["clave_moneda"] = "la moneda",
        ["incoterm"] = "el incoterm",
        ["valor_moneda"] = "el total de la factura"
    };

    public static List<string> WithoutResolved(IEnumerable<string> warnings, IEnumerable<FieldChange> headerChanges)
    {
        var completed = headerChanges
            .Where(change => change.NewValue is not null && LabelByHeaderColumn.ContainsKey(change.Field))
            .Select(change => LabelByHeaderColumn[change.Field])
            .ToList();
        return warnings.Where(warning => !completed.Any(label => IsAbout(warning, label))).ToList();
    }

    private static bool IsAbout(string warning, string label) =>
        warning == $"No se encontró {label}."
        || warning.StartsWith($"No se guardó {label} «", StringComparison.Ordinal)
        || warning.StartsWith($"Se recortó {label} a ", StringComparison.Ordinal)
        || warning.StartsWith(InvoiceLayoutRule.DefaultNoticePrefix(label), StringComparison.Ordinal);
}
