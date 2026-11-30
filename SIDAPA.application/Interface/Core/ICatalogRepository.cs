using SIDAPA.application.DTOs.Core.Referencias;
using SIDAPA.domain.Enums.Core;

namespace SIDAPA.application.Interface.Core;

/// <summary>Catálogos del Anexo 22 que se muestran en pantallas de captura.</summary>
public interface ICatalogRepository
{
    Task<IReadOnlyList<AduanaOptionDto>> GetActiveAduanasAsync(CancellationToken ct = default);
    Task<bool> IsActiveAduanaAsync(string aduanaCode, CancellationToken ct = default);

    /// <summary>
    /// Documentos de la lista de verificación del tipo de operación, obligatorios primero. No incluye los del expediente
    /// del cliente (constancia fiscal, acta constitutiva…): esos no se mandan en cada aviso.
    /// </summary>
    Task<IReadOnlyList<DocumentTypeOptionDto>> GetDocumentTypesAsync(OperationTypeEnum operationType, CancellationToken ct = default);
}
