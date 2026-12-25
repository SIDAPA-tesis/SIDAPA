using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.application.Interface.CaseFile.Expediente;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.Core;
using SIDAPA.presentation.Filters;
using SIDAPA.presentation.Models.CustomDeclaration.Invoices;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.Controllers.Web.CustomDeclaration.Invoices;

/// <summary>
/// HU-08 (SCRUM-83): subir el layout de Excel a la referencia y ver qué se cargó y qué filas no. Lo sube quien captura
/// (política Capture); el resultado lo consulta todo el personal.
/// </summary>
[Authorize(Policy = Policies.Staff)]
public class CargaFacturasController(IInvoiceLayoutService layouts, IExpedienteReviewService expedientes) : Controller
{
    // Un archivo del tamaño máximo más 1 MB para el resto del formulario. El archivo se valida aparte en application.
    private const long RequestLimit = DocumentFileRule.maxSizeInBytes + 1L * 1024 * 1024;

    private int? UserId => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    [HttpGet]
    [Authorize(Policy = Policies.Capture)]
    public async Task<IActionResult> Subir(int id, CancellationToken ct)
    {
        var model = new SubirLayoutViewModel { Id = id };
        return await CompletarAsync(model, ct) ? View(model) : NotFound();
    }

    [HttpPost]
    [ActionName(nameof(Subir))]
    [Authorize(Policy = Policies.Capture)]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(RequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    [TypeFilter(typeof(DomainExceptionFilter))]
    public async Task<IActionResult> SubirPost(SubirLayoutViewModel model, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Forbid();

        // Antes de cargar: si el filtro vuelve a pintar la vista, ya trae los datos de la referencia.
        if (!await CompletarAsync(model, ct))
            return NotFound();
        if (!ModelState.IsValid)
            return View(nameof(Subir), model);

        var archivo = model.Archivo!;
        await using var contenido = archivo.OpenReadStream();
        var carga = await layouts.LoadAsync(
            new LoadInvoiceLayoutDto(model.Id, archivo.FileName, archivo.Length, contenido, userId), ct);

        return RedirectToAction(nameof(Resultado), new { id = carga.Document.DocumentId });
    }

    /// <param name="id">Id del documento, igual que en <c>/Facturas/Documento/{id}</c>.</param>
    [HttpGet]
    public async Task<IActionResult> Resultado(int id, CancellationToken ct) =>
        await layouts.GetByDocumentAsync(id, ct) is { } carga ? View(ResultadoLayoutViewModel.Desde(carga)) : NotFound();

    private async Task<bool> CompletarAsync(SubirLayoutViewModel model, CancellationToken ct)
    {
        if (await expedientes.GetAsync(model.Id, ct) is not { } expediente)
            return false;

        model.Completar(expediente.Detail);
        return true;
    }
}
