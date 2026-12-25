using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Los obligatorios vacíos de un renglón, o de los datos generales, en una sola frase.</summary>
/// <param name="RenglonId">Renglón donde se completan; vacío si son de los datos generales.</param>
public record FaltantesSeccionViewModel(string Seccion, string Texto, InvoiceKey Clave, int? RenglonId)
{
    public static FaltantesSeccionViewModel De(int? numero, IEnumerable<MissingInvoiceField> faltantes, InvoiceKey clave, int? renglonId)
    {
        var campos = faltantes.Select(falta => CampoFactura.Etiqueta(falta.Field).ToLowerInvariant()).ToList();
        return new FaltantesSeccionViewModel(
            numero is null ? "Datos generales" : $"Renglón {numero}",
            $"{(campos.Count == 1 ? "falta" : "faltan")} {campos.Enumerar()}",
            clave, renglonId);
    }
}
