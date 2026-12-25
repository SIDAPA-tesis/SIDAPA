namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <param name="SeguridadBaja">El % de seguridad solo cuando quedó bajo el umbral; vacío si el dato no se resalta.</param>
public record DatoLeidoViewModel(string Texto, decimal? SeguridadBaja)
{
    public const string NoEncontrado = "No encontrado";

    // Un dato no encontrado también se resalta si el lector lo marcó dudoso: puede estar en la factura y no haberse leído.
    public static DatoLeidoViewModel De(string? texto, IReadOnlyDictionary<string, decimal>? bajas, string campo) =>
        new(texto ?? NoEncontrado, bajas is not null && bajas.TryGetValue(campo, out var seguridad) ? seguridad : null);
}
