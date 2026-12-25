using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.presentation.Models.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.test.Models.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="DatosUnidosViewModel"/> y del LN de <see cref="RenglonFacturaViewModel"/> (HU-08 / SCRUM-84).</summary>
public class DatosUnidosViewModelTests
{
    private static readonly InvoiceDetailLineDto Linea = new(5, 2, "SIS-101", "Crema", 1m, "6", 100m, 100m, "FRA");

    [Theory]
    [InlineData(0, 0, 0, null)]
    [InlineData(1, 0, 0, "1 identificador")]
    [InlineData(0, 1, 1, "1 permiso y 1 serie")]
    [InlineData(2, 3, 4, "2 identificadores, 3 permisos y 4 series")]
    public void Contar_SoloNombraLoQueHay(int identificadores, int permisos, int series, string? esperado) =>
        DatosUnidosViewModel.Contar(identificadores, permisos, series).ShouldBe(esperado);

    [Fact]
    public void De_RenglonSinNadaUnido_RegresaNull()
    {
        DatosUnidosViewModel.De(Linea).ShouldBeNull();
        DatosUnidosViewModel.De(Linea with { Identificadores = [], Permits = [], Series = [] }).ShouldBeNull();
    }

    [Fact]
    public void De_CadaDatoVaEnSuColumna()
    {
        var unidos = DatosUnidosViewModel.De(Linea with
        {
            Identificadores = [new InvoiceLineIdentificadorDto("TL", "EMU", "B", "C")],
            Permits = [new InvoiceLinePermitDto("C1", "FIRMA", "P-1", 1234.5m, 2.125m)],
            Series = [new InvoiceLineSeriesDto("HP", "X", "Y", "SN-1")]
        }).ShouldNotBeNull();

        unidos.Hojas.Select(hoja => hoja.Nombre).ShouldBe(["Identificadores", "Permisos", "Series"]);
        Celdas(unidos.Hojas[0]).ShouldBe(["Clave=TL", "Complemento 1=EMU", "Complemento 2=B", "Complemento 3=C"]);
        Celdas(unidos.Hojas[1]).ShouldBe(["Clave=C1", "Firma=FIRMA", "Número de permiso=P-1", "Valor en dólares=1,234.50", "Cantidad=2.125"]);
        Celdas(unidos.Hojas[2]).ShouldBe(["Marca=HP", "Modelo=X", "Submodelo=Y", "Número de serie=SN-1"]);
    }

    [Fact]
    public void De_SoloSeries_NoPintaLasHojasVacias() =>
        DatosUnidosViewModel.De(Linea with { Series = [new InvoiceLineSeriesDto(null, null, null, "SN-1")] })
            .ShouldNotBeNull().Hojas.ShouldHaveSingleItem().Nombre.ShouldBe("Series");

    [Theory]
    [InlineData(10, 10)]
    [InlineData(2, null)]      // igual al número que ya se ve en la pantalla
    [InlineData(null, null)]   // XML o PDF
    public void LnDelLayout_SoloCuandoDifiereDelNumeroDeLaPantalla(int? ln, int? esperado) =>
        new RenglonFacturaViewModel(Linea with { LayoutLineNumber = ln }, 31, PuedeEditar: false, EnEdicion: false, new HashSet<string>())
            .LnDelLayout.ShouldBe(esperado);

    private static IEnumerable<string> Celdas(HojaUnidaViewModel hoja) =>
        hoja.Columnas.Zip(hoja.Filas.ShouldHaveSingleItem(), (columna, celda) => $"{columna}={celda}");
}
