using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CustomDeclaration;

namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>HU-08 (SCRUM-82): carga de facturas desde el layout de Excel de la agencia.</summary>
public static class InvoiceLayoutRule
{
    public const string ReadSource = "Excel";
    public const string InvoicesSheet = "Facturas";

    // Valores por omisión que define la hoja "Descripcion" del propio layout para las celdas vacías.
    public const string DefaultCurrency = "USD";
    public const string DefaultIncoterm = "DAP";
    public const string DefaultBillingCountry = "USA";

    public const int MaxValuationMethodLength = 2;
    public const int FraccionLength = 8;
    public const int NicoLength = 2;
    public const int MaxCodeLength = 10;
    public const int MaxComplementLength = 40;
    public const int MaxPermitTextLength = 40;
    public const int MaxSeriesTextLength = 80;
    public const int MaxSheetLength = 31;   // tope de Excel para el nombre de una hoja
    public const int MaxReasonLength = 300;

    public static readonly IReadOnlyList<string> Extensions = [".xlsx", ".xls"];

    public static void EnsureIsExcel(string fileName)
    {
        if (!Extensions.Contains(Path.GetExtension(fileName).ToLowerInvariant()))
            throw new InvoiceLayoutNotExcelException();
    }

    // Una factura nueva después de "Factura confirmada" quedaría sin confirmar en un pedimento que ya avanzó.
    public static bool CanLoad(ReferenciaStatusEnum status) => status < ReferenciaStatusEnum.FACTURA_CONFIRMADA;

    public static void EnsureCanLoad(ReferenciaStatusEnum status)
    {
        if (!CanLoad(status))
            throw new ReferenciaNotOpenToInvoicesException();
    }

    public static string DefaultNotice(string label, string taken) => $"{DefaultNoticePrefix(label)} se tomó {taken}.";

    public static string DefaultNoticePrefix(string label) => $"El layout no trae {label}:";

    /// <summary>El layout trae fracción y NICO juntos (3304999900); la fracción son los primeros 8 dígitos.</summary>
    public static (string? Fraccion, string? Nico) SplitFraccion(string? digits) => digits?.Length switch
    {
        FraccionLength => (digits, null),
        FraccionLength + NicoLength => (digits[..FraccionLength], digits[FraccionLength..]),
        _ => (null, null)
    };
}
