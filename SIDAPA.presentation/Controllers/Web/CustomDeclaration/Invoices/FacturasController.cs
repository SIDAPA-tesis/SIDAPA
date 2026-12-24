using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIDAPA.application.Interface.CustomDeclaration.Invoices;
using SIDAPA.presentation.Models.CustomDeclaration.Invoices;
using SIDAPA.presentation.Security;

namespace SIDAPA.presentation.Controllers.Web.CustomDeclaration.Invoices;

/// <summary>HU-06 (SCRUM-75): consulta de la factura leída y de la precisión de la lectura. Corregirla es HU-07.</summary>
[Authorize(Policy = Policies.Staff)]
public class FacturasController(IInvoiceQueryService facturas) : Controller
{
    /// <param name="id">Id del documento, no de la factura: el expediente no conoce las facturas.</param>
    [HttpGet]
    public async Task<IActionResult> Documento(int id, CancellationToken ct)
    {
        var factura = await facturas.GetByDocumentAsync(id, ct);
        return factura is null ? NotFound() : View(FacturaLeidaViewModel.Desde(factura));
    }

    [HttpGet]
    public async Task<IActionResult> Precision(CancellationToken ct) =>
        View(PrecisionLecturaViewModel.Desde(await facturas.GetAccuracyAsync(ct)));
}
