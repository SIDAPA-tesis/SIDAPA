using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.presentation.Filters;
using SIDAPA.presentation.Models.CustomDeclaration.Invoices;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.Controllers.Web.CustomDeclaration.Invoices;

/// <summary>
/// HU-06 (SCRUM-75): consulta de la factura leída y de la precisión de la lectura. HU-07 (SCRUM-78, SCRUM-80): corregirla
/// y confirmarla, solo Capturador y Administrador (política Capture).
/// </summary>
[Authorize(Policy = Policies.Staff)]
public class FacturasController(
    IInvoiceQueryService facturas,
    IInvoiceEditingService edicion,
    IAuthorizationService authorization) : Controller
{
    private const string Renglones = "renglones";
    private const string DatosGenerales = "datos-generales";

    [TempData] public string? Mensaje { get; set; }
    [TempData] public string? MensajeGenerales { get; set; }

    private int? UserId => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    [HttpGet]
    public async Task<IActionResult> Documento(int id, int? facturaId, int? renglon, bool generales, CancellationToken ct)
    {
        var model = new FacturaLeidaViewModel { Id = id, FacturaId = facturaId, Renglon = renglon, Generales = generales };
        if (!await CompletarAsync(model, ct))
            return NotFound();

        model.Mensaje = Mensaje;
        model.MensajeGenerales = MensajeGenerales;
        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = Policies.Capture)]
    [ValidateAntiForgeryToken]
    [TypeFilter(typeof(DomainExceptionFilter), Arguments = new object[] { nameof(Documento) })]
    public async Task<IActionResult> EditarGenerales(FacturaLeidaViewModel model, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Forbid();
        if (model.EdicionGenerales is not { } formulario)
            return BadRequest();

        // Antes de guardar: si algo falla, la vista ya trae la factura con el formulario abierto.
        model.Generales = true;
        if (!await CompletarAsync(model, ct))
            return NotFound();
        if (!ModelState.IsValid)
            return View(nameof(Documento), model);

        var cambios = await edicion.UpdateHeaderAsync(formulario.ToDto(model.Clave), userId, ct);

        MensajeGenerales = FacturaLeidaViewModel.MensajeGuardados(cambios);
        return RedirectToAction(nameof(Documento), null, new { id = model.Id, facturaId = model.FacturaId }, DatosGenerales);
    }

    [HttpPost]
    [Authorize(Policy = Policies.Capture)]
    [ValidateAntiForgeryToken]
    [TypeFilter(typeof(DomainExceptionFilter), Arguments = new object[] { nameof(Documento) })]
    public async Task<IActionResult> EditarRenglon(FacturaLeidaViewModel model, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Forbid();
        if (model.Edicion is not { } formulario || model.Renglon is not { } renglonId)
            return BadRequest();

        // Antes de guardar: si algo falla, la vista ya trae la factura.
        if (!await CompletarAsync(model, ct))
            return NotFound();
        if (!ModelState.IsValid)
            return View(nameof(Documento), model);

        var resultado = await edicion.UpdateLineAsync(formulario.ToDto(model.Clave, renglonId), userId, ct);

        Mensaje = FacturaLeidaViewModel.MensajeRenglon(resultado);
        return RedirectToAction(nameof(Documento), null, new { id = model.Id, facturaId = model.FacturaId }, Renglones);
    }

    [HttpPost]
    [Authorize(Policy = Policies.Capture)]
    [ValidateAntiForgeryToken]
    [TypeFilter(typeof(DomainExceptionFilter), Arguments = new object[] { nameof(Documento) })]
    public async Task<IActionResult> Confirmar(FacturaLeidaViewModel model, CancellationToken ct)
    {
        if (UserId is not { } userId)
            return Forbid();
        if (!await CompletarAsync(model, ct))
            return NotFound();

        model.SenalarFaltantes = true;
        Mensaje = FacturaLeidaViewModel.MensajeConfirmada(await edicion.ConfirmAsync(model.Clave, userId, ct));
        return RedirectToAction(nameof(Documento), null, new { id = model.Id, facturaId = model.FacturaId }, Renglones);
    }

    [HttpGet]
    public async Task<IActionResult> Precision(CancellationToken ct) =>
        View(PrecisionLecturaViewModel.Desde(await facturas.GetAccuracyAsync(ct)));

    private async Task<bool> CompletarAsync(FacturaLeidaViewModel model, CancellationToken ct)
    {
        var factura = await facturas.GetByDocumentAsync(model.Clave, ct);
        if (factura is null)
            return false;

        var puedeCapturar = (await authorization.AuthorizeAsync(User, Policies.Capture)).Succeeded;
        var opcionesRenglon = puedeCapturar && model.Renglon is not null ? await edicion.GetLineOptionsAsync(ct) : null;
        var opcionesGenerales = puedeCapturar && model.Generales ? await edicion.GetHeaderOptionsAsync(ct) : null;

        model.Completar(factura, puedeCapturar, opcionesRenglon, opcionesGenerales);
        return true;
    }
}
