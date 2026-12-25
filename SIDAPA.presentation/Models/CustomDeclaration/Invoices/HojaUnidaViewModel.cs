namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Las filas de una hoja del layout que le tocaron a un renglón, listas para pintarse como tabla.</summary>
public record HojaUnidaViewModel(string Nombre, IReadOnlyList<string> Columnas, IReadOnlyList<IReadOnlyList<string?>> Filas);
