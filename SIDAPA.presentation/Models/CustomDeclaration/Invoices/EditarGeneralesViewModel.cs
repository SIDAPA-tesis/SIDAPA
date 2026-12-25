using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>
/// Formulario de los datos generales (SCRUM-80). Ninguno es [Required]: se puede guardar lo que ya se sabe y completar el
/// resto después; quien los exige es «Confirmar factura».
/// </summary>
public class EditarGeneralesViewModel : EdicionLecturaViewModel
{
    [Display(Name = "Número de factura")]
    public string? Numero { get; set; }

    [Display(Name = "Fecha")]
    public DateOnly? Fecha { get; set; }

    [Display(Name = "Moneda")]
    public string? Moneda { get; set; }

    [Display(Name = "Incoterm")]
    public string? Incoterm { get; set; }

    [Display(Name = "Total")]
    public decimal? Total { get; set; }

    [BindNever, ValidateNever] public int DocumentoId { get; private set; }
    [BindNever, ValidateNever] public IEnumerable<SelectListItem> Monedas { get; private set; } = [];
    [BindNever, ValidateNever] public IEnumerable<SelectListItem> Incoterms { get; private set; } = [];

    public static EditarGeneralesViewModel Desde(InvoiceDetailDto factura) => new()
    {
        Numero = factura.InvoiceNumber,
        Fecha = factura.InvoiceDate,
        Moneda = factura.CurrencyCode,
        Incoterm = factura.IncotermCode,
        Total = factura.Total
    };

    public void Completar(int documentoId, InvoiceDetailDto factura, InvoiceHeaderOptionsDto opciones)
    {
        DocumentoId = documentoId;
        Bajas = factura.LowConfidence;
        Monedas = Lista(opciones.Currencies);
        Incoterms = Lista(opciones.Incoterms);
    }

    public UpdateInvoiceHeaderDto ToDto(int documentoId) => new(documentoId, Numero, Fecha, Moneda, Incoterm, Total);

    public static int MaxNumero => InvoiceReadingRule.MaxInvoiceNumberLength;

    // La clave va primero, al revés que en los renglones: así se encuentra tecleándola (FOB, USD).
    private static IEnumerable<SelectListItem> Lista(IEnumerable<CatalogOptionDto> opciones) =>
        opciones.Select(opcion => new SelectListItem($"{opcion.Code}: {opcion.Name.TrimEnd('.')}", opcion.Code));
}
