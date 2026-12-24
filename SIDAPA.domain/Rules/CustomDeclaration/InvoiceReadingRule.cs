namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>Lectura automática de facturas con sidapa-reader (HU-06).</summary>
public static class InvoiceReadingRule
{
    public const int MaxInvoiceNumberLength = 40;
    public const int MaxPartNumberLength = 50;
    public const int MaxDescriptionLength = 300;
    public const int MaxSupplierNameLength = 150;
    public const int MaxSupplierTaxIdLength = 30;
    public const int MaxSupplierAddressLength = 250;

    // HU-07: por debajo de este % el dato se resalta en amarillo para que el Capturador lo revise.
    public const decimal LowConfidenceThreshold = 85m;
    public const decimal MaxConfidence = 100m;

    public static bool IsLowConfidence(decimal? confidence) => confidence < LowConfidenceThreshold;

    public static bool IsValidConfidence(decimal confidence) => confidence is >= 0 and <= MaxConfidence;

    // Solo los formatos que el lector ya sabe leer; PDF y Excel entran cuando existan sus lectores.
    public static readonly IReadOnlyList<string> ReadableExtensions = [".xml"];

    public static bool IsReadable(string fileName) =>
        ReadableExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());

    // El Apéndice 7 del Anexo 22 numera sin ceros a la izquierda (6 = Pieza); el CFDI de comercio exterior trae "06".
    public static string NormalizeUnitCode(string code)
    {
        var withoutLeadingZeros = code.Trim().TrimStart('0');
        return withoutLeadingZeros.Length == 0 ? "0" : withoutLeadingZeros;
    }
}
