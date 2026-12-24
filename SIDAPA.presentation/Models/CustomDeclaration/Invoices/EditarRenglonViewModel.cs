using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Formulario de un renglón (SCRUM-78). Los límites de cada número los revisa <c>InvoiceLineRule</c>.</summary>
public class EditarRenglonViewModel
{
    [Display(Name = "Cantidad")]
    [Required(ErrorMessage = "Escribe la cantidad.")]
    public decimal? Cantidad { get; set; }

    [Display(Name = "Unidad de medida")]
    [Required(ErrorMessage = "Elige la unidad de medida.")]
    public string? Unidad { get; set; }

    [Display(Name = "Precio unitario")]
    [Required(ErrorMessage = "Escribe el precio unitario.")]
    public decimal? PrecioUnitario { get; set; }

    [Display(Name = "Descripción")]
    public string? Descripcion { get; set; }

    [Display(Name = "País de origen")]
    public string? PaisOrigen { get; set; }

    [Display(Name = "Peso (kg)")]
    public decimal? Peso { get; set; }

    [BindNever, ValidateNever] public int DocumentoId { get; private set; }
    [BindNever, ValidateNever] public InvoiceDetailLineDto Linea { get; private set; } = null!;
    [BindNever, ValidateNever] public IEnumerable<SelectListItem> Unidades { get; private set; } = [];
    [BindNever, ValidateNever] public IEnumerable<SelectListItem> Paises { get; private set; } = [];

    public static EditarRenglonViewModel Desde(InvoiceDetailLineDto linea) => new()
    {
        Cantidad = linea.Quantity,
        Unidad = linea.UnitCode,
        PrecioUnitario = linea.UnitPrice,
        Descripcion = linea.Description,
        PaisOrigen = linea.OriginCountryCode,
        Peso = linea.WeightKg
    };

    public void Completar(int documentoId, InvoiceDetailLineDto linea, InvoiceLineOptionsDto opciones)
    {
        DocumentoId = documentoId;
        Linea = linea;
        Unidades = Lista(opciones.Units);
        Paises = Lista(opciones.Countries);
    }

    // Llamar solo con el modelo ya validado: los obligatorios no vienen vacíos.
    public UpdateInvoiceLineDto ToDto(int documentoId, int renglonId) =>
        new(documentoId, renglonId, Cantidad!.Value, Unidad!, PrecioUnitario!.Value, Descripcion, PaisOrigen, Peso);

    public decimal? SeguridadBaja(string campo) =>
        Linea.LowConfidence is { } bajas && bajas.TryGetValue(campo, out var seguridad) ? seguridad : null;

    public string? Resalte(string campo) => SeguridadBaja(campo) is null ? null : "bg-warning-subtle border-warning";

    public static int MaxDescripcion => InvoiceReadingRule.MaxDescriptionLength;

    private static IEnumerable<SelectListItem> Lista(IEnumerable<CatalogOptionDto> opciones) =>
        opciones.Select(opcion => new SelectListItem($"{opcion.Name} ({opcion.Code})", opcion.Code));
}
