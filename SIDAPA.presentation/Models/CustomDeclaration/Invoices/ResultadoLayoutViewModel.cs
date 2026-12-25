using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Qué se cargó de un layout de Excel y qué filas no, con su motivo (HU-08).</summary>
public record ResultadoLayoutViewModel(
    InvoiceDocumentDto Documento,
    IReadOnlyList<FacturaCargadaViewModel> Facturas,
    int Renglones,
    IReadOnlyList<SkippedLayoutRowDto> NoCargadas)
{
    public static ResultadoLayoutViewModel Desde(InvoiceLayoutLoadDto carga) => new(
        carga.Document,
        carga.Invoices.Select(factura => new FacturaCargadaViewModel(carga.Document.DocumentId, factura)).ToList(),
        carga.LineCount,
        carga.SkippedRows);

    public string Resumen =>
        $"{Contar(Facturas.Count, "Se cargó 1 factura", "Se cargaron {0} facturas")} con {Contar(Renglones, "1 renglón", "{0} renglones")}.";

    public string ResumenUnidos
    {
        get
        {
            var identificadores = Facturas.Sum(f => f.Factura.IdentificadorCount);
            var permisos = Facturas.Sum(f => f.Factura.PermitCount);
            var series = Facturas.Sum(f => f.Factura.SeriesCount);
            return DatosUnidosViewModel.Contar(identificadores, permisos, series) is { } unidos
                ? $"{(identificadores + permisos + series == 1 ? "Se unió" : "Se unieron")} {unidos} a su renglón."
                : "Ningún renglón trae identificadores, permisos ni series.";
        }
    }

    public string ResumenNoCargadas => Contar(NoCargadas.Count, "1 fila no se cargó", "{0} filas no se cargaron");

    private static string Contar(int cantidad, string uno, string varios) =>
        cantidad == 1 ? uno : string.Format(varios, cantidad);
}
