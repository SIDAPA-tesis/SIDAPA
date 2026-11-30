using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.domain.Enums.Core;

namespace SIDAPA.presentation.Models.CaseFile.Expediente;

public record RequisitoExpedienteViewModel(
    int ReferenciaId, string Nombre, bool Obligatorio, string Etiqueta, string Color, int? DocumentoId, bool Seleccionado)
{
    public static RequisitoExpedienteViewModel Desde(ChecklistItemDto item, int referenciaId, int? documentoAbierto)
    {
        var seleccionado = item.DocumentId is not null && item.DocumentId == documentoAbierto;

        // Un opcional que no llegó no es un problema: no se pinta como Faltante.
        return !item.IsMandatory && item.Status == DocumentStatusEnum.FALTANTE
            ? new(referenciaId, item.Name, false, "No recibido", "secondary", item.DocumentId, seleccionado)
            : new(referenciaId, item.Name, item.IsMandatory, item.Status.Etiqueta(), item.Status.ColorBootstrap(), item.DocumentId, seleccionado);
    }
}
