using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

public record FacturaCargadaViewModel(int DocumentoId, LoadedInvoiceDto Factura)
{
    // Sin alguno de los dos importes no hay con qué comparar: el aviso de la factura ya lo dice.
    public bool NoCuadra => Factura.Total is { } total && Factura.LinesTotal is { } suma && total != suma;

    public string Suma => Factura.LinesTotal is null ? "Incompleta" : FacturaLeidaViewModel.Importe(Factura.LinesTotal);

    public string? Unidos => DatosUnidosViewModel.Contar(Factura.IdentificadorCount, Factura.PermitCount, Factura.SeriesCount);

    public string? Avisos => Factura.Warnings.Count switch
    {
        0 => null,
        1 => "1 aviso",
        var cantidad => $"{cantidad} avisos"
    };
}
