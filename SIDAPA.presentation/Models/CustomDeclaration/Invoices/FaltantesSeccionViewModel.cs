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
            $"{(campos.Count == 1 ? "falta" : "faltan")} {Enumerar(campos)}",
            clave, renglonId);
    }

    private static string Enumerar(IReadOnlyList<string> campos)
    {
        if (campos.Count == 1)
            return campos[0];

        var ultimo = campos[^1];
        // «e» y no «y» antes de i: moneda e incoterm.
        return $"{string.Join(", ", campos.SkipLast(1))} {(ultimo.StartsWith('i') ? "e" : "y")} {ultimo}";
    }
}
