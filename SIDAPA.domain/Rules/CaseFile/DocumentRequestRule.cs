using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CaseFile;
using SIDAPA.domain.Exceptions.CoreException;
using SIDAPA.domain.Rules.Core;

namespace SIDAPA.domain.Rules.CaseFile;

/// <summary>
/// Solicitudes de documentos faltantes (HU-04 / HU-05, ope_solicitud_documento).
/// La referencia está en "En espera de documentos" PORQUE tiene solicitudes abiertas: regresa a
/// "En revisión" solo cuando el cliente atendió la última.
/// </summary>
public static class DocumentRequestRule
{
    /// <summary>Igual que la observación de la revisión (HU-03); la columna nota admite 500, pero el aviso al cliente también la lleva.</summary>
    public const int MaxNoteLength = 300;

    /// <summary>El cliente solo puede subir el documento de una solicitud abierta de una referencia que lo espera.</summary>
    public static void EnsureCanAttend(ReferenciaStatusEnum referenciaStatus, bool alreadyAttended)
    {
        if (alreadyAttended)
            throw new DocumentRequestAlreadyAttendedException();

        if (referenciaStatus != ReferenciaStatusEnum.EN_ESPERA_DE_DOCUMENTOS)
            throw new ReferenciaNotAwaitingDocumentsException();
    }

    /// <summary>true cuando ya no queda ninguna solicitud abierta en la referencia.</summary>
    public static bool ShouldReturnToReview(int openRequests)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(openRequests);
        return openRequests == 0;
    }

    /// <summary>
    /// HU-04: se le pide al cliente lo que no llegó o llegó mal. Un archivo RECIBIDO todavía no se revisa y uno
    /// CORRECTO ya cumple: pedirlos otra vez solo lo confundiría.
    /// </summary>
    public static bool CanBeRequested(DocumentStatusEnum checklistStatus) =>
        checklistStatus is DocumentStatusEnum.FALTANTE or DocumentStatusEnum.ERROR;

    /// <param name="checklist">La lista de verificación de la referencia, con el estado que calcula <see cref="ExpedienteRule.ChecklistStatus"/>.</param>
    public static void EnsureCanRequest(
        IReadOnlyCollection<DocumentTypeEnum> selected,
        IEnumerable<(DocumentTypeEnum Type, DocumentStatusEnum Status)> checklist)
    {
        if (selected.Count == 0)
            throw new NoDocumentsSelectedException();

        var requestable = checklist.Where(c => CanBeRequested(c.Status)).Select(c => c.Type).ToHashSet();
        if (!selected.All(requestable.Contains))
            throw new DocumentNotRequestableException();
    }

    public static string? NormalizeNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
            return null;

        var trimmed = note.Trim();
        if (trimmed.Length > MaxNoteLength)
            throw new NotesTooLongException(MaxNoteLength);
        return trimmed;
    }

    /// <summary>
    /// Aviso al cliente (panel y correo) con la lista exacta de lo que falta. Debe caber en
    /// <see cref="NotificationRule.MaxMessageLength"/>: si no cabe con la nota, la nota se queda solo en el panel
    /// ("Documentos que te pedimos" la muestra en cada documento); si ni la lista cabe, se cortan los últimos
    /// y se dice cuántos más hay.
    /// </summary>
    public static string ClientMessage(string referenciaNumber, IReadOnlyList<string> documentNames, string? note)
    {
        var header = $"Necesitamos estos documentos de tu referencia {referenciaNumber}:";
        var list = string.Join("\n", documentNames.Select(n => $"- {n}"));

        string[] candidates =
        [
            note is null ? $"{header}\n{list}" : $"{header}\n{list}\nNota: {note}",
            $"{header}\n{list}\nLa nota del Capturador está en SIDAPA.",
            $"{header}\n{list}"
        ];
        var fits = candidates.FirstOrDefault(m => m.Length <= NotificationRule.MaxMessageLength);
        if (fits is not null)
            return fits;

        // Solo pasa si se piden casi todos los documentos del catálogo: los nombres más largos rebasan 80 caracteres.
        for (var shown = documentNames.Count - 1; shown > 0; shown--)
        {
            var message = $"{header}\n{string.Join("\n", documentNames.Take(shown).Select(n => $"- {n}"))}\n"
                          + $"- y {documentNames.Count - shown} más: revisa «Documentos que te pedimos» en SIDAPA.";
            if (message.Length <= NotificationRule.MaxMessageLength)
                return message;
        }

        return $"{header} {documentNames.Count} documentos. Revisa «Documentos que te pedimos» en SIDAPA.";
    }
}
