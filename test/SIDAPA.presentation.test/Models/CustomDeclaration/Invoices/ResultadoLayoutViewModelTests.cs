using SIDAPA.application.DTOs.CustomDeclaration.Invoices;
using SIDAPA.presentation.Models.CustomDeclaration.Invoices;

namespace SIDAPA.presentation.test.Models.CustomDeclaration.Invoices;

/// <summary>Pruebas de <see cref="ResultadoLayoutViewModel"/> y <see cref="FacturaCargadaViewModel"/> (HU-08 / SCRUM-83, SCRUM-84).</summary>
public class ResultadoLayoutViewModelTests
{
    private static LoadedInvoiceDto Factura(int renglones = 1, decimal? total = 100m, decimal? suma = 100m, params string[] avisos) =>
        new(90, "F-1", renglones, "USD", total, suma, avisos, IsConfirmed: false);

    private static ResultadoLayoutViewModel Resultado(LoadedInvoiceDto[] facturas, int noCargadas = 0) =>
        ResultadoLayoutViewModel.Desde(new InvoiceLayoutLoadDto(new InvoiceDocumentDto(31, "layout.xls", 7, "R-000007"), facturas,
            Enumerable.Range(1, noCargadas).Select(fila => new SkippedLayoutRowDto("Datos", fila, null, null, "Sin LN")).ToList()));

    [Fact]
    public void Resumen_VariasFacturas_SumaLosRenglonesDeTodas() =>
        Resultado([Factura(renglones: 400), Factura(renglones: 10)]).Resumen.ShouldBe("Se cargaron 2 facturas con 410 renglones.");

    [Fact]
    public void Resumen_UnaFacturaYUnRenglon_VaEnSingular() =>
        Resultado([Factura()]).Resumen.ShouldBe("Se cargó 1 factura con 1 renglón.");

    [Fact]
    public void ResumenUnidos_VariasFacturas_SumaLosDeTodas() =>
        Resultado([Factura() with { IdentificadorCount = 2, SeriesCount = 1 }, Factura() with { PermitCount = 1, SeriesCount = 3 }])
            .ResumenUnidos.ShouldBe("Se unieron 2 identificadores, 1 permiso y 4 series a su renglón.");

    [Fact]
    public void ResumenUnidos_UnoSolo_VaEnSingular() =>
        Resultado([Factura() with { PermitCount = 1 }]).ResumenUnidos.ShouldBe("Se unió 1 permiso a su renglón.");

    [Fact]
    public void ResumenUnidos_ArchivoSinEsosDatos_LoDice() =>
        Resultado([Factura()]).ResumenUnidos.ShouldBe("Ningún renglón trae identificadores, permisos ni series.");

    [Theory]
    [InlineData(1, "1 fila no se cargó")]
    [InlineData(2, "2 filas no se cargaron")]
    public void ResumenNoCargadas_ConcuerdaConLaCantidad(int cantidad, string esperado) =>
        Resultado([Factura()], cantidad).ResumenNoCargadas.ShouldBe(esperado);

    [Theory]
    [InlineData("100.00", "100", false)]
    [InlineData("100.00", "99.99", true)]
    [InlineData("100.00", null, false)]   // falta un importe: no hay con qué comparar
    [InlineData(null, "100.00", false)]
    public void NoCuadra_SoloSiLosDosImportesExistenYDifieren(string? total, string? suma, bool esperado) =>
        new FacturaCargadaViewModel(31, Factura(total: Numero(total), suma: Numero(suma))).NoCuadra.ShouldBe(esperado);

    [Fact]
    public void Suma_ConUnImporteFaltante_DiceQueEstaIncompleta() =>
        new FacturaCargadaViewModel(31, Factura(suma: null)).Suma.ShouldBe("Incompleta");

    [Fact]
    public void Avisos_CuentaLosDeLaFactura()
    {
        new FacturaCargadaViewModel(31, Factura()).Avisos.ShouldBeNull();
        new FacturaCargadaViewModel(31, Factura(avisos: ["a"])).Avisos.ShouldBe("1 aviso");
        new FacturaCargadaViewModel(31, Factura(avisos: ["a", "b"])).Avisos.ShouldBe("2 avisos");
    }

    // decimal no se puede usar en InlineData.
    private static decimal? Numero(string? texto) =>
        texto is null ? null : decimal.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);
}
