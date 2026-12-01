using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.domain.Enums.Core;

namespace SIDAPA.presentation.Models.CaseFile.Expediente;

/// <param name="Solicitable">Lleva checkbox para "Solicitar al cliente": falta o viene con error y el usuario puede pedirlo.</param>
/// <param name="SeSolicita">El checkbox sale marcado.</param>
public record RequisitoExpedienteViewModel(
    int ReferenciaId, DocumentTypeEnum Tipo, string Nombre, bool Obligatorio, string Etiqueta, string Color, int? DocumentoId,
    bool Seleccionado, bool Solicitable = false, bool SeSolicita = false)
{
    /// <param name="solicitados">Lo que el Capturador marcó en el POST que falló; null en el GET.</param>
    public static RequisitoExpedienteViewModel Desde(ChecklistItemDto item, int referenciaId, int? documentoAbierto,
        bool puedeSolicitar = false, IReadOnlyCollection<DocumentTypeEnum>? solicitados = null)
    {
        var seleccionado = item.DocumentId is not null && item.DocumentId == documentoAbierto;
        var solicitable = puedeSolicitar && item.CanBeRequested;
        // Sin un POST previo salen marcados los obligatorios que faltan: el caso normal se envía con un clic.
        var seSolicita = solicitable && (solicitados?.Contains(item.Type) ?? item.IsMandatory);

        // Un opcional que no llegó no es un problema: no se pinta como Faltante.
        return !item.IsMandatory && item.Status == DocumentStatusEnum.FALTANTE
            ? new(referenciaId, item.Type, item.Name, false, "No recibido", "secondary", item.DocumentId, seleccionado, solicitable, seSolicita)
            : new(referenciaId, item.Type, item.Name, item.IsMandatory, item.Status.Etiqueta(), item.Status.ColorBootstrap(),
                item.DocumentId, seleccionado, solicitable, seSolicita);
    }
}
