using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Página "Cargar layout de facturas" (HU-08): un archivo de Excel para una referencia.</summary>
public class SubirLayoutViewModel
{
    /// <summary>Id de la referencia; viene en la ruta.</summary>
    public int Id { get; set; }

    [Required(ErrorMessage = "Elige el archivo de Excel con el layout de facturas.")]
    public IFormFile? Archivo { get; set; }

    [BindNever] public string ReferenciaNumber { get; private set; } = "";
    [BindNever] public string Cliente { get; private set; } = "";
    [BindNever] public bool AceptaFacturas { get; private set; }

    public SubirLayoutViewModel Completar(ExpedienteDetailDto referencia)
    {
        ReferenciaNumber = referencia.ReferenciaNumber;
        Cliente = referencia.ClientName;
        AceptaFacturas = InvoiceLayoutRule.CanLoad(referencia.Status);
        return this;
    }
}
