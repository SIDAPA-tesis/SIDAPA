using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using SIDAPA.application.DTOs.Core.Referencias;
using SIDAPA.domain.Enums.Core;
using SIDAPA.presentation.Models.CaseFile.ArrivalNotice;

namespace SIDAPA.presentation.test.Models.CaseFile.ArrivalNotice;

/// <summary>
/// Selector de tipo de documento del aviso de arribo (HU-02 / SCRUM-47): cada archivo necesita su tipo, y el
/// selector separa los obligatorios del expediente de los demás.
/// </summary>
public class NuevoAvisoViewModelTests
{
    private static IFormFile Archivo(string nombre) => new FormFile(Stream.Null, 0, 10, "Archivo", nombre);

    private static NuevoAvisoViewModel Aviso(params DocumentoItemViewModel[] documentos) => new()
    {
        FechaArribo = new DateOnly(2026, 12, 1),
        Aduana = "470",
        Documentos = [.. documentos]
    };

    private static List<ValidationResult> Validar(NuevoAvisoViewModel model)
    {
        var resultados = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), resultados, validateAllProperties: true);
        return resultados;
    }

    [Fact]
    public void Validate_ArchivoSinTipo_DiceQueArchivoEsYMarcaSuRenglon()
    {
        var model = Aviso(
            new DocumentoItemViewModel { Tipo = DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR, Archivo = Archivo("factura.pdf") },
            new DocumentoItemViewModel { Archivo = Archivo("bl.pdf") });

        var error = Validar(model).ShouldHaveSingleItem();

        error.ErrorMessage.ShouldBe("Indica qué documento es \"bl.pdf\".");
        error.MemberNames.ShouldBe(["Documentos[1].Tipo"]);
    }

    [Fact]
    public void Validate_TipoElegidoSinArchivo_NoEsError()
    {
        // Así llega el formulario vacío: factura y B/L sugeridos en los dos primeros renglones.
        var model = Aviso(
            new DocumentoItemViewModel { Tipo = DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR, Archivo = Archivo("factura.pdf") },
            new DocumentoItemViewModel { Tipo = DocumentTypeEnum.DOCUMENTO_TRANSPORTE });

        Validar(model).ShouldBeEmpty();
    }

    [Fact]
    public void RenglonDocumento_SeparaObligatoriosDeLosDemasSinPerderOrden()
    {
        DocumentTypeOptionDto[] tipos =
        [
            new(DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR, "Factura", IsMandatory: true),
            new(DocumentTypeEnum.DOCUMENTO_TRANSPORTE, "B/L", IsMandatory: true),
            new(DocumentTypeEnum.CERTIFICADO_PRUEBA_ORIGEN, "Certificado de origen", IsMandatory: false),
            new(DocumentTypeEnum.FICHA_TECNICA_HOJA_SEGURIDAD, "Ficha técnica", IsMandatory: false)
        ];

        var renglon = new RenglonDocumentoViewModel(0, new DocumentoItemViewModel(), tipos);

        renglon.Obligatorios.Select(t => t.Name).ShouldBe(["Factura", "B/L"]);
        renglon.Opcionales.Select(t => t.Name).ShouldBe(["Certificado de origen", "Ficha técnica"]);
    }
}
