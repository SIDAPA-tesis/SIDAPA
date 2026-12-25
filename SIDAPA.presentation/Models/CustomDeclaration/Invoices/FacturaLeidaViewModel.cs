using System.Globalization;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.CaseFile;
using SIDAPA.domain.Rules.Core;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

public record FacturaLeidaViewModel(InvoiceDocumentDto Documento, InvoiceDetailDto? Factura)
{
    public static FacturaLeidaViewModel Desde(ReadInvoiceDto dto) => new(dto.Document, dto.Invoice);

    public bool Coincide => Factura?.Difference == 0m;

    // Solo PDF y XML: es lo que Expedientes/Archivo sirve para mostrarse dentro del iframe.
    public bool TieneVistaPrevia =>
        DocumentFileRule.PreviewKindFor(Documento.FileName) is DocumentPreviewKindEnum.Pdf or DocumentPreviewKindEnum.Text;

    public bool HayDatosDudosos =>
        Factura is { } factura && (factura.LowConfidence is { Count: > 0 } || factura.Lines.Any(line => line.LowConfidence is { Count: > 0 }));

    public static decimal Umbral => InvoiceReadingRule.LowConfidenceThreshold;

    public const string SinNumero = "sin número";

    public static string? Fecha(DateOnly? valor) => valor?.Texto();

    public static string? Cantidad(decimal? valor) => valor?.ToString("#,0.###", CultureInfo.InvariantCulture);

    public static string? Precio(decimal? valor) => valor?.ToString("#,0.00###", CultureInfo.InvariantCulture);

    public static string Importe(decimal? valor) => valor?.ToString("N2", CultureInfo.InvariantCulture) ?? "No encontrado";
}
