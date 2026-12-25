namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Lo común de los formularios que corrigen datos leídos: resaltar los que se leyeron con baja seguridad.</summary>
public abstract class EdicionLecturaViewModel
{
    // Protegido: MVC no enlaza ni valida lo que no es público.
    protected IReadOnlyDictionary<string, decimal>? Bajas { get; set; }

    public decimal? SeguridadBaja(string campo) =>
        Bajas is not null && Bajas.TryGetValue(campo, out var seguridad) ? seguridad : null;

    public string? Resalte(string campo) => SeguridadBaja(campo) is null ? null : "bg-warning-subtle border-warning";
}
