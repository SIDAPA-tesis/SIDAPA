using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Enums.CaseFile;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.Core;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>
/// Factura leída (HU-06, HU-07). La enlazan los POST que corrigen un renglón y confirman la factura; el resto lo llena
/// <see cref="Completar"/>, para que <c>DomainExceptionFilter</c> pueda volver a pintarla con lo que se escribió.
/// </summary>
public class FacturaLeidaViewModel
{
    /// <summary>Id del documento, no de la factura: el expediente no conoce las facturas.</summary>
    public int Id { get; set; }

    /// <summary>Renglón con el formulario abierto.</summary>
    public int? Renglon { get; set; }

    public EditarRenglonViewModel? Edicion { get; set; }

    [BindNever, ValidateNever] public InvoiceDocumentDto Documento { get; private set; } = null!;
    [BindNever, ValidateNever] public InvoiceDetailDto? Factura { get; private set; }
    [BindNever, ValidateNever] public bool PuedeEditar { get; private set; }
    [BindNever, ValidateNever] public bool FormularioAbierto { get; private set; }
    [BindNever, ValidateNever] public bool SenalarFaltantes { get; set; }
    [BindNever, ValidateNever] public string? Mensaje { get; set; }

    /// <param name="puedeCapturar">El usuario tiene la política Capture; que no esté confirmada se revisa aquí.</param>
    public FacturaLeidaViewModel Completar(ReadInvoiceDto dto, bool puedeCapturar, InvoiceLineOptionsDto? opciones)
    {
        Documento = dto.Document;
        Factura = dto.Invoice;
        PuedeEditar = puedeCapturar && Factura is { IsConfirmed: false };

        var linea = PuedeEditar ? Factura!.Lines.FirstOrDefault(line => line.Id == Renglon) : null;
        FormularioAbierto = linea is not null && opciones is not null;
        if (FormularioAbierto)
        {
            Edicion ??= EditarRenglonViewModel.Desde(linea!);
            Edicion.Completar(Documento.DocumentId, linea!, opciones!);
        }

        return this;
    }

    public IReadOnlyList<MissingLineField> Faltantes => SenalarFaltantes ? Factura?.MissingFields ?? [] : [];

    public RenglonFacturaViewModel Fila(InvoiceDetailLineDto linea) => new(linea, Documento.DocumentId, PuedeEditar,
        FormularioAbierto && linea.Id == Renglon,
        Faltantes.Where(falta => falta.LineNumber == linea.Number).Select(falta => falta.Field).ToHashSet());

    public bool Coincide => Factura?.Difference == 0m;

    // Solo PDF y XML: es lo que Expedientes/Archivo sirve para mostrarse dentro del iframe.
    // ValidateNever: MVC lee las propiedades al validar el POST, antes de Completar, y Documento todavía está vacío.
    [ValidateNever]
    public bool TieneVistaPrevia =>
        DocumentFileRule.PreviewKindFor(Documento.FileName) is DocumentPreviewKindEnum.Pdf or DocumentPreviewKindEnum.Text;

    public bool HayDatosDudosos =>
        Factura is { } factura && (factura.LowConfidence is { Count: > 0 } || factura.Lines.Any(line => line.LowConfidence is { Count: > 0 }));

    public static string MensajeRenglon(UpdatedInvoiceLineDto resultado)
    {
        if (resultado.ChangedFields == 0)
            return $"El renglón {resultado.Number} no tenía cambios.";

        var suma = resultado.LinesTotal is null ? "." : $" y los renglones suman {Importe(resultado.LinesTotal)}.";
        return $"Renglón {resultado.Number} guardado: su importe es {Importe(resultado.Amount)}{suma}";
    }

    public static string MensajeConfirmada(ReferenciaStatusEnum? estatus) =>
        estatus == ReferenciaStatusEnum.FACTURA_CONFIRMADA
            ? "Factura confirmada. La referencia pasó a Factura confirmada."
            : "Factura confirmada. La referencia pasará a Factura confirmada cuando su expediente esté completo y todas sus facturas estén confirmadas.";

    public static decimal Umbral => InvoiceReadingRule.LowConfidenceThreshold;

    public const string SinNumero = "sin número";

    public static string? Fecha(DateOnly? valor) => valor?.Texto();

    public static string? Cantidad(decimal? valor) => valor?.ToString("#,0.###", CultureInfo.InvariantCulture);

    public static string? Precio(decimal? valor) => valor?.ToString("#,0.00###", CultureInfo.InvariantCulture);

    public static string Importe(decimal? valor) => valor?.ToString("N2", CultureInfo.InvariantCulture) ?? "No encontrado";
}
