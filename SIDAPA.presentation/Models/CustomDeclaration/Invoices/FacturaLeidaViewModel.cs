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
/// Factura leída (HU-06, HU-07). La enlazan los POST que corrigen y confirman la factura; el resto lo llena
/// <see cref="Completar"/>, para que <c>DomainExceptionFilter</c> pueda volver a pintarla con lo que se escribió.
/// </summary>
public class FacturaLeidaViewModel
{
    /// <summary>Id del documento, no de la factura: el expediente no conoce las facturas.</summary>
    public int Id { get; set; }

    /// <summary>Cuál de las facturas del documento; vacío si es la única o la primera.</summary>
    public int? FacturaId { get; set; }

    public InvoiceKey Clave => new(Id, FacturaId);

    /// <summary>Renglón con el formulario abierto.</summary>
    public int? Renglon { get; set; }

    /// <summary>Con el formulario de los datos generales abierto; si también viene un renglón, gana el renglón.</summary>
    public bool Generales { get; set; }

    public EditarRenglonViewModel? Edicion { get; set; }
    public EditarGeneralesViewModel? EdicionGenerales { get; set; }

    [BindNever, ValidateNever] public InvoiceDocumentDto Documento { get; private set; } = null!;
    [BindNever, ValidateNever] public InvoiceDetailDto? Factura { get; private set; }
    [BindNever, ValidateNever] public IReadOnlyList<DocumentInvoiceDto> FacturasDelDocumento { get; private set; } = [];
    [BindNever, ValidateNever] public bool PuedeEditar { get; private set; }
    [BindNever, ValidateNever] public bool RenglonAbierto { get; private set; }
    [BindNever, ValidateNever] public bool GeneralesAbierto { get; private set; }
    [BindNever, ValidateNever] public bool SenalarFaltantes { get; set; }
    [BindNever, ValidateNever] public string? Mensaje { get; set; }
    [BindNever, ValidateNever] public string? MensajeGenerales { get; set; }

    public bool FormularioAbierto => RenglonAbierto || GeneralesAbierto;

    /// <param name="puedeCapturar">El usuario tiene la política Capture; que no esté confirmada se revisa aquí.</param>
    public FacturaLeidaViewModel Completar(ReadInvoiceDto dto, bool puedeCapturar, InvoiceLineOptionsDto? opcionesRenglon,
        InvoiceHeaderOptionsDto? opcionesGenerales)
    {
        Documento = dto.Document;
        Factura = dto.Invoice;
        FacturasDelDocumento = dto.DocumentInvoices ?? [];
        PuedeEditar = puedeCapturar && Factura is { IsConfirmed: false };
        if (!PuedeEditar)
            return this;

        var linea = Factura!.Lines.FirstOrDefault(line => line.Id == Renglon);
        RenglonAbierto = linea is not null && opcionesRenglon is not null;
        GeneralesAbierto = !RenglonAbierto && opcionesGenerales is not null;
        if (RenglonAbierto)
        {
            Edicion ??= EditarRenglonViewModel.Desde(linea!);
            Edicion.Completar(Clave, linea!, opcionesRenglon!);
        }
        else if (GeneralesAbierto)
        {
            EdicionGenerales ??= EditarGeneralesViewModel.Desde(Factura);
            EdicionGenerales.Completar(Clave, Factura, opcionesGenerales!);
        }

        return this;
    }

    // Sin PuedeEditar no se señala nada: ya no habría cómo completarlo.
    private IReadOnlyList<MissingInvoiceField> Senalados => SenalarFaltantes && PuedeEditar ? Factura?.MissingFields ?? [] : [];

    [ValidateNever]
    public IReadOnlyList<FaltantesSeccionViewModel> Faltantes => Senalados
        .GroupBy(falta => falta.LineNumber)
        .Select(grupo => FaltantesSeccionViewModel.De(grupo.Key, grupo, Clave,
            Factura!.Lines.FirstOrDefault(linea => linea.Number == grupo.Key)?.Id))
        .ToList();

    public string? SenalGeneral(string columna) =>
        Senalados.Contains(new MissingInvoiceField(null, columna)) ? "bg-danger-subtle text-danger-emphasis rounded" : null;

    public RenglonFacturaViewModel Fila(InvoiceDetailLineDto linea) => new(linea, Clave, PuedeEditar,
        RenglonAbierto && linea.Id == Renglon,
        Senalados.Where(falta => falta.LineNumber == linea.Number).Select(falta => falta.Field).ToHashSet());

    /// <summary>La que se está viendo: la pedida en la URL o, sin ella, la primera.</summary>
    public bool EsActual(DocumentInvoiceDto factura) => factura.InvoiceId == (FacturaId ?? FacturasDelDocumento[0].InvoiceId);

    public bool Coincide => Factura?.Difference == 0m;

    public bool VieneDeLayout => Factura?.ReadSource == InvoiceLayoutRule.ReadSource;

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

    public static string MensajeGuardados(int cambios) =>
        cambios == 0 ? "Los datos generales no tenían cambios." : "Datos generales guardados.";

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
