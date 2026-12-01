using SIDAPA.domain.Enums.Core;
using SIDAPA.infraestructure.Repositories;
using SIDAPA.infraestructure.test.Persistence;

namespace SIDAPA.infraestructure.test.Repositories.CustomDeclaration.Catalogs;

/// <summary>
/// Pruebas de <see cref="CatalogRepository.GetDocumentTypesAsync"/> contra PostgreSQL real con el seed de
/// cat_documento_requerido: es la lista del selector de tipo de documento del aviso de arribo (HU-02 / SCRUM-47).
/// </summary>
[Collection(PostgresCollection.Name)]
public class CatalogRepositoryTests(PostgresFixture db)
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetDocumentTypesAsync_Importacion_ObligatoriosPrimeroYLuegoLosDemas()
    {
        await using var context = db.CreateContext();

        var tipos = await new CatalogRepository(context).GetDocumentTypesAsync(OperationTypeEnum.IMPORTACION, _ct);

        tipos.Where(t => t.IsMandatory).Select(t => t.Id).ShouldBe(
        [
            DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR,
            DocumentTypeEnum.LISTA_EMPAQUE,
            DocumentTypeEnum.DOCUMENTO_TRANSPORTE
        ]);
        tipos.Take(3).ShouldAllBe(t => t.IsMandatory);
        tipos.Select(t => t.Id).ShouldContain(DocumentTypeEnum.CERTIFICADO_PRUEBA_ORIGEN);
        tipos.Select(t => t.Id).ShouldContain(DocumentTypeEnum.PERMISOS_LICENCIAS_CERTIFICADOS_RRNA_NOM);
        tipos.Select(t => t.Id).ShouldContain(DocumentTypeEnum.FICHA_TECNICA_HOJA_SEGURIDAD);
        tipos.Select(t => t.Id).ShouldBeUnique();
        tipos.ShouldAllBe(t => !string.IsNullOrWhiteSpace(t.Name));
    }

    [Theory]
    [InlineData(OperationTypeEnum.IMPORTACION)]
    [InlineData(OperationTypeEnum.EXPORTACION)]
    public async Task GetDocumentTypesAsync_NoOfreceLosDocumentosDelExpedienteDelCliente(OperationTypeEnum operation)
    {
        await using var context = db.CreateContext();

        var tipos = await new CatalogRepository(context).GetDocumentTypesAsync(operation, _ct);

        // Constancia fiscal, 32-D, acta, identificación, domicilio y encargo conferido van una vez por cliente.
        tipos.ShouldNotContain(t => t.Id <= DocumentTypeEnum.ENCARGO_CONFERIDO_SAT);
    }

    [Fact]
    public async Task GetDocumentTypesAsync_Exportacion_SinPadronNiManifestacionDeValor()
    {
        await using var context = db.CreateContext();

        var tipos = await new CatalogRepository(context).GetDocumentTypesAsync(OperationTypeEnum.EXPORTACION, _ct);

        tipos.ShouldNotBeEmpty();
        tipos.Select(t => t.Id).ShouldNotContain(DocumentTypeEnum.PADRON_IMPORTADORES_SECTORES_ESPECIFICOS);
        tipos.Select(t => t.Id).ShouldNotContain(DocumentTypeEnum.MANIFESTACION_VALOR_HOJA_CALCULO);
    }
}
