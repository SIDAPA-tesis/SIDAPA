using Microsoft.EntityFrameworkCore;
using SIDAPA.application.DTOs.Core.Referencias;
using SIDAPA.application.Interface.Core;
using SIDAPA.domain.Enums.Core;
using SIDAPA.infraestructure.Persistence;

namespace SIDAPA.infraestructure.Repositories;

public class CatalogRepository(SidapaDbContext context) : ICatalogRepository
{
    public async Task<IReadOnlyList<AduanaOptionDto>> GetActiveAduanasAsync(CancellationToken ct = default) =>
        await context.Aduanas
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new AduanaOptionDto(x.Code, x.Name))
            .ToListAsync(ct);

    public Task<bool> IsActiveAduanaAsync(string aduanaCode, CancellationToken ct = default) =>
        context.Aduanas.AnyAsync(x => x.Code == aduanaCode && x.IsActive, ct);

    public async Task<IReadOnlyList<DocumentTypeOptionDto>> GetDocumentTypesAsync(OperationTypeEnum operationType,
        CancellationToken ct = default)
    {
        // Mismo criterio que ExpedienteRepository: clave de pedimento vacía = aplica a todas (en el aviso aún no se
        // conoce la clave). Un tipo puede venir dos veces (obligatorio y opcional): gana obligatorio.
        var rows = await context.RequiredDocuments
            .AsNoTracking()
            .Where(x => x.OperationTypeCode == (short)operationType
                        && (x.PedimentoKeyCode == null || x.PedimentoKeyCode == ""))
            .Select(x => new { x.DocumentTypeId, x.DocumentType.Name, x.IsMandatory })
            .ToListAsync(ct);

        return rows
            .GroupBy(r => (r.DocumentTypeId, r.Name))
            .Select(g => new DocumentTypeOptionDto((DocumentTypeEnum)g.Key.DocumentTypeId, g.Key.Name, g.Any(r => r.IsMandatory)))
            .OrderByDescending(o => o.IsMandatory)
            .ThenBy(o => o.Id)
            .ToList();
    }
}
