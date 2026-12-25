using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.application.DTOs.Core.Referencias;
using SIDAPA.domain.Enums.CaseFile;
using SIDAPA.domain.Enums.Core;
using SIDAPA.presentation.Models.CaseFile.Expediente;
using static SIDAPA.domain.Enums.Core.DocumentStatusEnum;
using static SIDAPA.domain.Enums.Core.DocumentTypeEnum;

namespace SIDAPA.presentation.test.Models.CaseFile.Expediente;

public class ExpedienteDetalleViewModelTests
{
    private static readonly TimeZoneInfo Mexico = TimeZoneInfo.CreateCustomTimeZone("MX", TimeSpan.FromHours(-6), "MX", "MX");

    private static ExpedienteReviewDto Review(ReferenciaStatusEnum status, params ChecklistItemDto[] checklist) => new(
        new ExpedienteDetailDto(7, "R-000007", "Importadora Norte", "AICM", "Importación", status, status.ToString(), null, null, null,
            new DateTime(2026, 11, 23, 18, 0, 0),
            [new ExpedienteDocumentDto(11, LISTA_EMPAQUE, "Lista", "lista.xlsx", 1536, RECIBIDO, "Cliente", new DateTime(2026, 11, 23, 18, 5, 0), null)],
            [], []),
        checklist,
        CanBeReviewed: status is ReferenciaStatusEnum.RECIBIDA or ReferenciaStatusEnum.EN_REVISION);

    [Fact]
    public void Completar_CuentaObligatoriosCorrectosYConvierteLaHora()
    {
        var model = new ExpedienteDetalleViewModel().Completar(Review(ReferenciaStatusEnum.EN_REVISION,
                new(FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR, "Factura", true, CORRECTO),
                new(LISTA_EMPAQUE, "Lista", true, RECIBIDO),
                new(POLIZA_SEGURO_TRANSPORTE, "Póliza", false, CORRECTO)),
            vistaPrevia: null, puedeMarcar: true, Mexico);

        model.Obligatorios.ShouldBe(2);
        model.ObligatoriosCorrectos.ShouldBe(1);
        model.Recibida.ShouldBe(new DateTime(2026, 11, 23, 12, 0, 0));
        model.Documentos.ShouldHaveSingleItem().Tamano.ShouldBe("1.5 KB");
        model.PuedeMarcar.ShouldBeTrue();
    }

    [Fact]
    public void Completar_ConPermisoPeroFueraDeRevision_NoPuedeMarcar()
    {
        var model = new ExpedienteDetalleViewModel().Completar(
            Review(ReferenciaStatusEnum.EXPEDIENTE_COMPLETO), null, puedeMarcar: true, Mexico);

        model.PuedeMarcar.ShouldBeFalse();
        model.Documentos.ShouldAllBe(d => !d.PuedeMarcar);
    }

    [Theory]
    [InlineData(ReferenciaStatusEnum.EXPEDIENTE_COMPLETO, true, true)]   // ya no se revisa, pero todavía acepta facturas
    [InlineData(ReferenciaStatusEnum.FACTURA_LEIDA, true, true)]
    [InlineData(ReferenciaStatusEnum.FACTURA_CONFIRMADA, true, false)]
    [InlineData(ReferenciaStatusEnum.EN_REVISION, false, false)]
    public void Completar_CargarLayout_SoloQuienCapturaYAntesDeConfirmarFacturas(
        ReferenciaStatusEnum estatus, bool puedeCapturar, bool esperado) =>
        new ExpedienteDetalleViewModel().Completar(Review(estatus), null, puedeCapturar, Mexico).PuedeCargarLayout.ShouldBe(esperado);

    [Fact]
    public void Completar_VistaPreviaDeOtraReferencia_SeIgnora()
    {
        var ajena = new DocumentPreviewDto(99, ReferenciaId: 8, "ajeno.pdf", DocumentPreviewKindEnum.Pdf, null);

        var model = new ExpedienteDetalleViewModel().Completar(Review(ReferenciaStatusEnum.EN_REVISION), ajena, true, Mexico);

        model.VistaPrevia.ShouldBeNull();
    }

    [Fact]
    public void Completar_VistaPreviaPropia_MarcaElDocumentoAbierto()
    {
        var propia = new DocumentPreviewDto(11, ReferenciaId: 7, "lista.xlsx", DocumentPreviewKindEnum.Spreadsheet, null);

        var model = new ExpedienteDetalleViewModel().Completar(Review(ReferenciaStatusEnum.EN_REVISION), propia, true, Mexico);

        var documento = model.Documentos.ShouldHaveSingleItem();
        documento.Seleccionado.ShouldBeTrue();
        documento.VistaPreviaAbierta.ShouldBe(11);
    }

    [Fact]
    public void Dialogo_SinVistaPrevia_NoSeAbre()
    {
        var model = new ExpedienteDetalleViewModel().Completar(Review(ReferenciaStatusEnum.EN_REVISION), null, true, Mexico);

        model.Dialogo.ShouldBeNull();
    }

    [Fact]
    public void Dialogo_ConVistaPrevia_LlevaElDocumentoAbiertoYLaConfirmacion()
    {
        var propia = new DocumentPreviewDto(11, ReferenciaId: 7, "lista.xlsx", DocumentPreviewKindEnum.Spreadsheet, null);

        var model = new ExpedienteDetalleViewModel().Completar(Review(ReferenciaStatusEnum.EN_REVISION), propia, true, Mexico);
        model.Mensaje = "Documento marcado como Correcto.";

        var dialogo = model.Dialogo.ShouldNotBeNull();
        dialogo.Archivo.ShouldBe(propia);
        dialogo.Documento.ShouldNotBeNull().Id.ShouldBe(11);
        dialogo.Documento.PuedeMarcar.ShouldBeTrue();
        dialogo.Mensaje.ShouldBe("Documento marcado como Correcto.");
    }

    [Theory]
    [InlineData(true, 0,"Todos los documentos obligatorios están correctos: la referencia pasó a Expediente completo.")]
    [InlineData(false, 0, "Documento marcado como Con error.")]
    [InlineData(false, 1, "Documento marcado como Con error. Falta 1 documento obligatorio por marcar como correcto.")]
    [InlineData(false, 2, "Documento marcado como Con error. Faltan 2 documentos obligatorios por marcar como correctos.")]
    public void Confirmacion_DiceQueCambioYCuantoFalta(bool changed, int missing, string expected)
    {
        var resultado = new ExpedienteStatusDto(7, ReferenciaStatusEnum.EN_REVISION, [],
            Enumerable.Repeat(LISTA_EMPAQUE, missing).ToList(), IsComplete: false, changed);

        ExpedienteDetalleViewModel.Confirmacion(resultado, ERROR).ShouldBe(expected);
    }

    [Fact]
    public void Requisito_OpcionalSinArchivo_NoSePintaComoFaltante()
    {
        var opcional = RequisitoExpedienteViewModel.Desde(new(POLIZA_SEGURO_TRANSPORTE, "Póliza", false, FALTANTE), 7, null);
        var obligatorio = RequisitoExpedienteViewModel.Desde(new(LISTA_EMPAQUE, "Lista", true, FALTANTE), 7, null);

        (opcional.Etiqueta, opcional.Color).ShouldBe(("No recibido", "secondary"));
        (obligatorio.Etiqueta, obligatorio.Color).ShouldBe(("Faltante", "warning"));
    }

    [Fact]
    public void Completar_VistaPreviaAbierta_ResaltaElRequisitoDeEseArchivo()
    {
        var propia = new DocumentPreviewDto(11, ReferenciaId: 7, "lista.xlsx", DocumentPreviewKindEnum.Spreadsheet, null);

        var model = new ExpedienteDetalleViewModel().Completar(Review(ReferenciaStatusEnum.EN_REVISION,
                new(LISTA_EMPAQUE, "Lista", true, RECIBIDO, DocumentId: 11),
                new(POLIZA_SEGURO_TRANSPORTE, "Póliza", false, FALTANTE)),
            propia, true, Mexico);

        model.Requisitos.Select(r => (r.ReferenciaId, r.DocumentoId, r.Seleccionado)).ShouldBe([(7, 11, true), (7, null, false)]);
    }

    [Theory]
    [InlineData(1, 1, new[] { 1 })]
    [InlineData(1, 3, new[] { 1, 2, 3 })]
    [InlineData(1, 9, new[] { 1, 2, 3, 4, 5 })]
    [InlineData(5, 9, new[] { 3, 4, 5, 6, 7 })]
    [InlineData(9, 9, new[] { 5, 6, 7, 8, 9 })]
    public void Bandeja_PaginasVisibles_CincoAlrededorDeLaActual(int pagina, int totalPaginas, int[] esperadas)
    {
        var bandeja = new BandejaExpedientesViewModel([], null, false, pagina, totalPaginas, totalPaginas * 20);

        bandeja.PaginasVisibles.ShouldBe(esperadas);
    }

    [Fact]
    public void Bandeja_Ruta_SoloLlevaLosFiltrosQueSeUsan()
    {
        new BandejaExpedientesViewModel([], null, false, 1, 2, 30).Ruta(2).ShouldBe(new Dictionary<string, string> { ["pagina"] = "2" });
        new BandejaExpedientesViewModel([], "norte", true, 1, 2, 30).Ruta(2).Keys.ShouldBe(["pagina", "q", "porRevisar"]);
    }

    // ------------------------------------------------------------------ Solicitar al cliente (HU-04 · SCRUM-58)

    [Fact]
    public void Requisito_SinPost_MarcaDeInicioSoloLosObligatoriosQueFaltanOVienenMal()
    {
        RequisitoExpedienteViewModel Con(bool obligatorio, DocumentStatusEnum estado) =>
            RequisitoExpedienteViewModel.Desde(new(LISTA_EMPAQUE, "Lista", obligatorio, estado), 7, null, puedeSolicitar: true);

        (Con(true, FALTANTE).Solicitable, Con(true, FALTANTE).SeSolicita).ShouldBe((true, true));
        (Con(true, ERROR).Solicitable, Con(true, ERROR).SeSolicita).ShouldBe((true, true));
        (Con(false, FALTANTE).Solicitable, Con(false, FALTANTE).SeSolicita).ShouldBe((true, false));   // opcional: se puede, no se sugiere
        (Con(true, RECIBIDO).Solicitable, Con(true, CORRECTO).Solicitable).ShouldBe((false, false));
    }

    [Fact]
    public void Requisito_SinPermiso_NoLlevaCheckbox() =>
        RequisitoExpedienteViewModel.Desde(new(LISTA_EMPAQUE, "Lista", true, FALTANTE), 7, null, puedeSolicitar: false)
            .Solicitable.ShouldBeFalse();

    [Fact]
    public void Completar_TrasUnPostFallido_ConservaLaSeleccionDelCapturador()
    {
        var model = new ExpedienteDetalleViewModel { Solicitados = [POLIZA_SEGURO_TRANSPORTE] }.Completar(
            Review(ReferenciaStatusEnum.EN_REVISION,
                new(DOCUMENTO_TRANSPORTE, "B/L", true, FALTANTE),
                new(POLIZA_SEGURO_TRANSPORTE, "Póliza", false, FALTANTE)),
            null, true, Mexico);

        model.PuedeSolicitar.ShouldBeTrue();
        model.Requisitos.Select(r => (r.Tipo, r.SeSolicita)).ShouldBe([(DOCUMENTO_TRANSPORTE, false), (POLIZA_SEGURO_TRANSPORTE, true)]);
    }

    [Theory]
    [InlineData(ReferenciaStatusEnum.EN_ESPERA_DE_DOCUMENTOS, true)]   // ya se pidieron: hay que esperar al cliente
    [InlineData(ReferenciaStatusEnum.EN_REVISION, false)]               // Glosador
    public void Completar_FueraDeRevisionOSinPermiso_NoPuedeSolicitar(ReferenciaStatusEnum status, bool puedeMarcar)
    {
        var model = new ExpedienteDetalleViewModel().Completar(
            Review(status, new ChecklistItemDto(DOCUMENTO_TRANSPORTE, "B/L", true, FALTANTE)), null, puedeMarcar, Mexico);

        model.PuedeSolicitar.ShouldBeFalse();
    }

    [Fact]
    public void Completar_TodoLlego_NoHayNadaQueSolicitar()
    {
        var model = new ExpedienteDetalleViewModel().Completar(
            Review(ReferenciaStatusEnum.EN_REVISION, new ChecklistItemDto(DOCUMENTO_TRANSPORTE, "B/L", true, RECIBIDO)), null, true, Mexico);

        model.PuedeSolicitar.ShouldBeFalse();
    }

    [Fact]
    public void Completar_Solicitudes_AgrupaCadaEnvioConvierteLaHoraYDiceQueSeEntrego()
    {
        var primerEnvio = new DateTime(2026, 11, 24, 18, 0, 0);
        var segundoEnvio = new DateTime(2026, 11, 26, 17, 0, 0);
        var review = Review(ReferenciaStatusEnum.EN_REVISION);
        review = review with
        {
            Detail = review.Detail with
            {
                // Como las regresa el repositorio: la más reciente primero.
                Requests =
                [
                    new(3, POLIZA_SEGURO_TRANSPORTE, "Póliza", null, "Capturador Dos", segundoEnvio, null),
                    new(1, DOCUMENTO_TRANSPORTE, "B/L", "Ilegible", "Capturador Uno", primerEnvio, new DateTime(2026, 11, 25, 15, 30, 0)),
                    new(2, LISTA_EMPAQUE, "Lista", "Ilegible", "Capturador Uno", primerEnvio, null)
                ]
            }
        };

        var model = new ExpedienteDetalleViewModel().Completar(review, null, true, Mexico);

        model.Solicitudes.Count.ShouldBe(2);

        var reciente = model.Solicitudes[0];
        reciente.PidioNombre.ShouldBe("Capturador Dos");
        reciente.Pedida.ShouldBe(new DateTime(2026, 11, 26, 11, 0, 0));
        reciente.Nota.ShouldBeNull();
        reciente.Documentos.ShouldBe([new DocumentoSolicitadoViewModel("Póliza", null)]);
        reciente.Resumen.ShouldBe("1 documento");
        reciente.Estado.ShouldBe("Pendiente");
        reciente.Color.ShouldBe("warning");

        var anterior = model.Solicitudes[1];
        anterior.PidioNombre.ShouldBe("Capturador Uno");
        anterior.Pedida.ShouldBe(new DateTime(2026, 11, 24, 12, 0, 0));
        anterior.Nota.ShouldBe("Ilegible");
        anterior.Documentos.ShouldBe(
        [
            new DocumentoSolicitadoViewModel("B/L", new DateTime(2026, 11, 25, 9, 30, 0)),
            new DocumentoSolicitadoViewModel("Lista", null)
        ]);
        anterior.Resumen.ShouldBe("2 documentos");
        anterior.Estado.ShouldBe("1 de 2 entregados");
        anterior.Completa.ShouldBeFalse();
    }

    [Fact]
    public void Solicitud_ConTodoEntregado_EstaCompleta()
    {
        var solicitud = new SolicitudExpedienteViewModel("Capturador Uno", new DateTime(2026, 11, 24, 12, 0, 0), null,
            [new("B/L", new DateTime(2026, 11, 25, 9, 30, 0)), new("Lista", new DateTime(2026, 11, 25, 9, 40, 0))]);

        solicitud.Completa.ShouldBeTrue();
        solicitud.Estado.ShouldBe("Entregada");
        solicitud.Color.ShouldBe("success");
    }

    [Fact]
    public void ConfirmacionSolicitud_UnoOVarios()
    {
        ExpedienteDetalleViewModel.ConfirmacionSolicitud(new("R-000007", ["B/L"])).ShouldBe(
            "Se le pidió al cliente «B/L». La referencia pasó a En espera de documentos y el cliente ya recibió el aviso.");
        ExpedienteDetalleViewModel.ConfirmacionSolicitud(new("R-000007", ["B/L", "Lista"])).ShouldBe(
            "Se le pidieron al cliente 2 documentos: B/L, Lista. La referencia pasó a En espera de documentos y el cliente ya recibió el aviso.");
    }
}
