using System.Globalization;
using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.Models.CustomDeclaration.Invoices;

/// <summary>Identificadores, permisos y series que el layout de Excel unió a un renglón por su LN (HU-08 / SCRUM-84).</summary>
public record DatosUnidosViewModel(int Renglon, string Resumen, IReadOnlyList<HojaUnidaViewModel> Hojas)
{
    /// <returns><c>null</c> si al renglón no se le unió nada.</returns>
    public static DatosUnidosViewModel? De(InvoiceDetailLineDto linea)
    {
        var identificadores = linea.Identificadores ?? [];
        var permisos = linea.Permits ?? [];
        var series = linea.Series ?? [];
        if (Contar(identificadores.Count, permisos.Count, series.Count) is not { } resumen)
            return null;

        HojaUnidaViewModel[] hojas =
        [
            new("Identificadores", ["Clave", "Complemento 1", "Complemento 2", "Complemento 3"],
                identificadores.Select(i => new[] { i.Code, i.Complement1, i.Complement2, i.Complement3 }).ToList()),
            new("Permisos", ["Clave", "Firma", "Número de permiso", "Valor en dólares", "Cantidad"],
                permisos.Select(p => new[]
                {
                    p.Code, p.DischargeSignature, p.PermitNumber, p.ValueInUsd?.ToString("N2", CultureInfo.InvariantCulture),
                    FacturaLeidaViewModel.Cantidad(p.Quantity)
                }).ToList()),
            new("Series", ["Marca", "Modelo", "Submodelo", "Número de serie"],
                series.Select(s => new[] { s.Brand, s.Model, s.Submodel, s.SerialNumber }).ToList())
        ];
        return new DatosUnidosViewModel(linea.Number, resumen, hojas.Where(hoja => hoja.Filas.Count > 0).ToList());
    }

    /// <summary>«2 identificadores, 1 permiso y 4 series»; <c>null</c> si no hay ninguno.</summary>
    public static string? Contar(int identificadores, int permisos, int series)
    {
        var partes = new List<string>();
        Agregar(identificadores, "identificador", "identificadores");
        Agregar(permisos, "permiso", "permisos");
        Agregar(series, "serie", "series");
        return partes.Count == 0 ? null : partes.Enumerar();

        void Agregar(int cantidad, string uno, string varios)
        {
            if (cantidad > 0)
                partes.Add($"{cantidad} {(cantidad == 1 ? uno : varios)}");
        }
    }
}
