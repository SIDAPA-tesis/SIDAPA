using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using SIDAPA.application.DTOs.CaseFile.Documents;
using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.application.DTOs.Core.Referencias;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Rules.CustomDeclaration;
using SIDAPA.presentation.Models.CaseFile.Documents;

namespace SIDAPA.presentation.Models.CaseFile.Expediente;

/// <summary>
/// Detalle del expediente (HU-03). Lo enlazan el GET (<c>/Expedientes/Detalle/7?documento=3</c>), el POST que marca un
/// documento y el de "Solicitar al cliente" (HU-04); el resto lo llena <see cref="Completar"/>, para que
/// <c>DomainExceptionFilter</c> pueda volver a pintarlo.
/// </summary>
public class ExpedienteDetalleViewModel
{
    /// <summary>
    /// Los checkboxes viven en los renglones de la lista de verificación y el formulario va al pie de la tarjeta:
    /// se unen con el atributo <c>form</c> para no anidar formularios ni repetir la lista.
    /// </summary>
    public const string FormularioSolicitud = "solicitud-cliente";

    public int Id { get; set; }
    public int? Documento { get; set; }
    public int DocumentoMarcado { get; set; }
    public DocumentStatusEnum Estado { get; set; }
    public string? Nota { get; set; }
    public List<DocumentTypeEnum>? Solicitados { get; set; }
    public string? NotaSolicitud { get; set; }

    // ValidateNever: MVC valida el modelo antes de Completar y daría "The Referencia field is required".
    [BindNever, ValidateNever] public ExpedienteDetailDto Referencia { get; private set; } = null!;
    [BindNever] public DateTime Recibida { get; private set; }
    [BindNever] public IReadOnlyList<DocumentoRecibidoViewModel> Documentos { get; private set; } = [];
    [BindNever] public IReadOnlyList<RequisitoExpedienteViewModel> Requisitos { get; private set; } = [];
    [BindNever] public int ObligatoriosCorrectos { get; private set; }
    [BindNever] public int Obligatorios { get; private set; }
    [BindNever] public bool EnRevision { get; private set; }
    [BindNever] public bool PuedeMarcar { get; private set; }
    [BindNever] public bool PuedeSolicitar { get; private set; }
    [BindNever] public bool PuedeCargarLayout { get; private set; }
    [BindNever] public IReadOnlyList<SolicitudExpedienteViewModel> Solicitudes { get; private set; } = [];
    [BindNever] public DocumentPreviewDto? VistaPrevia { get; private set; }
    [BindNever] public string? Mensaje { get; set; }

    [BindNever]
    public VistaPreviaViewModel? Dialogo => VistaPrevia is null
        ? null
        : new(VistaPrevia, Documentos.FirstOrDefault(d => d.Seleccionado), Mensaje);

    /// <param name="puedeMarcar">El usuario tiene la política Capture; el estatus se revisa aquí.</param>
    public ExpedienteDetalleViewModel Completar(
        ExpedienteReviewDto review, DocumentPreviewDto? vistaPrevia, bool puedeMarcar, TimeZoneInfo zonaHoraria)
    {
        Referencia = review.Detail;
        Recibida = SolicitudesPendientesViewModel.HoraLocal(review.Detail.CreatedAt, zonaHoraria);
        EnRevision = review.CanBeReviewed;
        PuedeMarcar = puedeMarcar && review.CanBeReviewed;
        PuedeCargarLayout = puedeMarcar && InvoiceLayoutRule.CanLoad(review.Detail.Status);

        // Un ?documento= de otra referencia no se abre aquí.
        VistaPrevia = vistaPrevia?.ReferenciaId == review.Detail.Id ? vistaPrevia : null;

        Documentos = review.Detail.Documents
            .Select(d => new DocumentoRecibidoViewModel(
                review.Detail.Id, d.Id, d.TypeName, d.FileName, Tamano(d.SizeInBytes), d.Status, d.UploadedByName,
                SolicitudesPendientesViewModel.HoraLocal(d.UploadedAt, zonaHoraria),
                d.Id == VistaPrevia?.DocumentId, PuedeMarcar, VistaPrevia?.DocumentId, d.Note,
                d.Type == DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR))
            .ToList();

        Requisitos = review.Checklist
            .Select(c => RequisitoExpedienteViewModel.Desde(c, review.Detail.Id, VistaPrevia?.DocumentId, PuedeMarcar, Solicitados))
            .ToList();
        PuedeSolicitar = Requisitos.Any(r => r.Solicitable);
        Obligatorios = review.Checklist.Count(c => c.IsMandatory);
        ObligatoriosCorrectos = review.Checklist.Count(c => c.IsMandatory && c.Status == DocumentStatusEnum.CORRECTO);

        Solicitudes = SolicitudExpedienteViewModel.Agrupar(review.Detail.Requests, zonaHoraria);
        return this;
    }

    public static string ConfirmacionSolicitud(DocumentsRequestedDto resultado)
    {
        var documentos = resultado.DocumentNames.Count == 1
            ? $"Se le pidió al cliente «{resultado.DocumentNames[0]}»"
            : $"Se le pidieron al cliente {resultado.DocumentNames.Count} documentos: {string.Join(", ", resultado.DocumentNames)}";
        return $"{documentos}. La referencia pasó a En espera de documentos y el cliente ya recibió el aviso.";
    }

    public static string Confirmacion(ExpedienteStatusDto resultado, DocumentStatusEnum marca)
    {
        if (resultado.StatusChanged)
            return "Todos los documentos obligatorios están correctos: la referencia pasó a Expediente completo.";

        var faltan = resultado.MissingDocuments.Count;
        var marcado = $"Documento marcado como {marca.Etiqueta()}.";
        return faltan switch
        {
            0 => marcado,
            1 => $"{marcado} Falta 1 documento obligatorio por marcar como correcto.",
            _ => $"{marcado} Faltan {faltan} documentos obligatorios por marcar como correctos."
        };
    }

    private static string Tamano(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => (bytes / 1024d).ToString("0.#", CultureInfo.InvariantCulture) + " KB",
        _ => (bytes / (1024d * 1024)).ToString("0.#", CultureInfo.InvariantCulture) + " MB"
    };
}
