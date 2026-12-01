using SIDAPA.application.DTOs.CaseFile.Documents;
using SIDAPA.application.DTOs.CaseFile.Expediente;
using SIDAPA.application.Interface.CaseFile.Expediente;
using SIDAPA.application.Interface.Core;
using SIDAPA.application.Services.CaseFile.Documents;
using SIDAPA.application.Services.Core;
using SIDAPA.application.test.Fakes;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CaseFile;
using SIDAPA.domain.Exceptions.CoreException;
using SIDAPA.domain.Rules.CaseFile;
using static SIDAPA.domain.Enums.Core.DocumentStatusEnum;
using static SIDAPA.domain.Enums.Core.DocumentTypeEnum;
using static SIDAPA.domain.Enums.Core.ReferenciaStatusEnum;

namespace SIDAPA.application.test.Services.CaseFile.Documents;

/// <summary>
/// <see cref="DocumentRequestService.RequestAsync"/> (SCRUM-58 · HU-04 "Solicitar al cliente"): el Capturador pide los
/// documentos faltantes con una nota, queda quién y cuándo, la referencia pasa a En espera de documentos y el cliente
/// recibe la lista. Las solicitudes y el estatus son fakes en memoria; el candado y el rollback reales los prueba
/// infraestructura.
/// </summary>
public class DocumentRequestServiceRequestTests
{
    private const int ReferenciaId = 7;
    private const string ReferenciaNumber = "R-000007";
    private const int ClientId = 10;
    private const int CapturadorId = 3;
    private const string Bl = "Documento de Transporte (B/L)";
    private const string Lista = "Lista de Empaque";
    private const string Factura = "Factura Comercial";
    private const string Poliza = "Póliza de Seguro";
    private static readonly DateTime Now = DateTime.SpecifyKind(FixedTimeProvider.Default.UtcDateTime, DateTimeKind.Unspecified);

    private readonly FakeReferenciaRepository _referencias = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeDocumentRequestRepository _requests;
    private readonly IExpedienteRepository _expedientes = Substitute.For<IExpedienteRepository>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly DocumentRequestService _service;
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private ReferenciaEntity _referencia = null!;

    public DocumentRequestServiceRequestTests()
    {
        _requests = new FakeDocumentRequestRepository(_referencias);
        var documents = new FakeDocumentRepository();
        _service = new DocumentRequestService(
            _requests, _referencias, documents, new DocumentService(documents, new DocumentFileValidator(), new FakeCloudStorage()),
            _expedientes, _unitOfWork, _notifications, new FixedTimeProvider());
    }

    /// <summary>Importación: factura, lista y B/L obligatorios; póliza opcional.</summary>
    private void GivenReferencia(ReferenciaStatusEnum status, params ExpedienteDocumentDto[] documents)
    {
        _referencia = _referencias.Seed(new ReferenciaEntity
        {
            Id = ReferenciaId,
            ReferenciaNumber = ReferenciaNumber,
            ClientId = ClientId,
            StatusId = (short)status
        });
        _expedientes.GetDetailAsync(ReferenciaId, Arg.Any<CancellationToken>()).Returns(new ExpedienteDetailDto(
            ReferenciaId, ReferenciaNumber, "Importadora Norte", "AICM", "Importación", status, status.ToString(), null, null, null,
            new DateTime(2026, 11, 23, 10, 0, 0), documents,
            [
                new RequiredDocumentDto(FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR, Factura, true),
                new RequiredDocumentDto(LISTA_EMPAQUE, Lista, true),
                new RequiredDocumentDto(DOCUMENTO_TRANSPORTE, Bl, true),
                new RequiredDocumentDto(POLIZA_SEGURO_TRANSPORTE, Poliza, false)
            ],
            []));
    }

    private static ExpedienteDocumentDto Document(int id, DocumentTypeEnum type, DocumentStatusEnum status) =>
        new(id, type, type.ToString(), $"{type}.pdf", 1024, status, "Cliente demo", new DateTime(2026, 11, 23, 10, 5, 0), null);

    private Task<DocumentsRequestedDto> Request(string? note, params DocumentTypeEnum[] types) =>
        _service.RequestAsync(new RequestDocumentsDto(ReferenciaId, types, CapturadorId, note), _ct);

    private async Task NothingSavedNorNotified()
    {
        _requests.Requests.ShouldBeEmpty();
        _referencias.Changes.ShouldBeEmpty();
        _unitOfWork.Committed.ShouldBe(0);
        await _notifications.DidNotReceiveWithAnyArgs().NotifyClientAsync(default, default!);
    }

    // ------------------------------------------------------------------ camino feliz

    [Fact]
    public async Task RequestAsync_BlFaltante_CreaLaSolicitudConQuienYCuandoYPasaAEnEspera()
    {
        GivenReferencia(EN_REVISION, Document(1, FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR, CORRECTO));

        var result = await Request("  El B/L no es legible  ", DOCUMENTO_TRANSPORTE);

        var saved = _requests.Requests.ShouldHaveSingleItem();
        saved.ReferenciaId.ShouldBe(ReferenciaId);
        saved.DocumentTypeId.ShouldBe((short)DOCUMENTO_TRANSPORTE);
        saved.RequestedByUserId.ShouldBe(CapturadorId);
        saved.RequestedAt.ShouldBe(Now);
        saved.Note.ShouldBe("El B/L no es legible");
        saved.AttendedAt.ShouldBeNull();
        _referencias.Changes.ShouldHaveSingleItem().ShouldBe((EN_REVISION, EN_ESPERA_DE_DOCUMENTOS, CapturadorId));
        _referencias.Locked.ShouldContain(ReferenciaId);
        _unitOfWork.Committed.ShouldBe(1);
        result.ReferenciaNumber.ShouldBe(ReferenciaNumber);
        result.DocumentNames.ShouldBe([Bl]);
    }

    [Fact]
    public async Task RequestAsync_AvisaAlClienteConLaListaExactaYLaNota()
    {
        GivenReferencia(EN_REVISION);

        await Request("El B/L no es legible", DOCUMENTO_TRANSPORTE, LISTA_EMPAQUE);

        await _notifications.Received(1).NotifyClientAsync(
            ClientId,
            $"Necesitamos estos documentos de tu referencia {ReferenciaNumber}:\n- {Lista}\n- {Bl}\nNota: El B/L no es legible",
            ReferenciaId, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RequestAsync_ReferenciaRecibida_PasaPrimeroPorEnRevision()
    {
        GivenReferencia(RECIBIDA);

        await Request(null, DOCUMENTO_TRANSPORTE);

        _referencias.Changes.Select(c => (c.From, c.To)).ShouldBe([(RECIBIDA, EN_REVISION), (EN_REVISION, EN_ESPERA_DE_DOCUMENTOS)]);
        ((ReferenciaStatusEnum)_referencia.StatusId).ShouldBe(EN_ESPERA_DE_DOCUMENTOS);
    }

    [Fact]
    public async Task RequestAsync_VariosDocumentosRepetidos_UnaSolicitudPorTipoEnElOrdenDeLaLista()
    {
        GivenReferencia(EN_REVISION);

        var result = await Request(null, POLIZA_SEGURO_TRANSPORTE, DOCUMENTO_TRANSPORTE, POLIZA_SEGURO_TRANSPORTE);

        _requests.Requests.Select(r => (DocumentTypeEnum)r.DocumentTypeId).ShouldBe([POLIZA_SEGURO_TRANSPORTE, DOCUMENTO_TRANSPORTE]);
        _requests.Requests.ShouldAllBe(r => r.Note == null);
        result.DocumentNames.ShouldBe([Bl, Poliza]);   // obligatorios primero, como en la pantalla
    }

    [Fact]
    public async Task RequestAsync_DocumentoConError_SePuedePedirDeNuevo()
    {
        GivenReferencia(EN_REVISION, Document(1, LISTA_EMPAQUE, ERROR));

        await Request("Faltan los pesos por caja", LISTA_EMPAQUE);

        _requests.Requests.ShouldHaveSingleItem().DocumentTypeId.ShouldBe((short)LISTA_EMPAQUE);
    }

    [Fact]
    public async Task RequestAsync_ArchivoMarcadoComoFaltante_SePuedePedir()
    {
        // el cliente subió otra cosa como B/L y el Capturador lo marcó Faltante (HU-03)
        GivenReferencia(EN_REVISION, Document(1, DOCUMENTO_TRANSPORTE, FALTANTE));

        await Request(null, DOCUMENTO_TRANSPORTE);

        _requests.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RequestAsync_ReferenciaSinCapturador_SeLaAsignaAQuienPide()
    {
        GivenReferencia(RECIBIDA);

        await Request(null, DOCUMENTO_TRANSPORTE);

        _referencia.CapturadorId.ShouldBe(CapturadorId);
    }

    // ------------------------------------------------------------------ nota

    [Fact]
    public async Task RequestAsync_NotaDeEspacios_SeGuardaComoNull()
    {
        GivenReferencia(EN_REVISION);

        await Request("   ", DOCUMENTO_TRANSPORTE);

        _requests.Requests.ShouldHaveSingleItem().Note.ShouldBeNull();
    }

    [Fact]
    public async Task RequestAsync_NotaEnElLimite_SeGuarda()
    {
        GivenReferencia(EN_REVISION);

        await Request(new string('x', DocumentRequestRule.MaxNoteLength), DOCUMENTO_TRANSPORTE);

        _requests.Requests.ShouldHaveSingleItem().Note!.Length.ShouldBe(DocumentRequestRule.MaxNoteLength);
    }

    [Fact]
    public async Task RequestAsync_NotaDemasiadoLarga_SeRechazaSinAbrirTransaccion()
    {
        GivenReferencia(EN_REVISION);

        await Should.ThrowAsync<NotesTooLongException>(() =>
            Request(new string('x', DocumentRequestRule.MaxNoteLength + 1), DOCUMENTO_TRANSPORTE));

        _unitOfWork.Begun.ShouldBe(0);
        await NothingSavedNorNotified();
    }

    // ------------------------------------------------------------------ qué se puede pedir

    [Fact]
    public async Task RequestAsync_SinDocumentos_SeRechazaSinAbrirTransaccion()
    {
        GivenReferencia(EN_REVISION);

        await Should.ThrowAsync<NoDocumentsSelectedException>(() => Request("Nota"));

        _unitOfWork.Begun.ShouldBe(0);
        await NothingSavedNorNotified();
    }

    [Theory]
    [InlineData(RECIBIDO)]   // llegó y todavía no se revisa
    [InlineData(CORRECTO)]
    public async Task RequestAsync_DocumentoQueYaLlego_SeRechazaSinGuardarNada(DocumentStatusEnum status)
    {
        GivenReferencia(EN_REVISION, Document(1, DOCUMENTO_TRANSPORTE, status));

        await Should.ThrowAsync<DocumentNotRequestableException>(() => Request(null, LISTA_EMPAQUE, DOCUMENTO_TRANSPORTE));

        _unitOfWork.RolledBack.ShouldBe(1);
        await NothingSavedNorNotified();
    }

    [Fact]
    public async Task RequestAsync_DocumentoFueraDeLaListaDeVerificacion_SeRechaza()
    {
        // la constancia fiscal es del expediente del cliente, no de la operación
        GivenReferencia(EN_REVISION);

        await Should.ThrowAsync<DocumentNotRequestableException>(() => Request(null, CONSTANCIA_SITUACION_FISCAL));

        await NothingSavedNorNotified();
    }

    // ------------------------------------------------------------------ estatus

    [Theory]
    [InlineData(EN_ESPERA_DE_DOCUMENTOS)]   // ya se pidieron: hay que esperar al cliente
    [InlineData(EXPEDIENTE_COMPLETO)]
    public async Task RequestAsync_ReferenciaFueraDeRevision_SeRechazaSinGuardarNada(ReferenciaStatusEnum status)
    {
        GivenReferencia(status);

        await Should.ThrowAsync<ExpedienteNotInReviewException>(() => Request(null, DOCUMENTO_TRANSPORTE));

        _unitOfWork.RolledBack.ShouldBe(1);
        await NothingSavedNorNotified();
    }

    [Fact]
    public async Task RequestAsync_OtroUsuarioCambioElEstatus_SeRechazaYNoAvisa()
    {
        GivenReferencia(EN_REVISION);
        _referencias.SimulateConcurrentChange = true;

        await Should.ThrowAsync<ExpedienteNotInReviewException>(() => Request(null, DOCUMENTO_TRANSPORTE));

        _unitOfWork.RolledBack.ShouldBe(1);
        await NothingSavedNorNotified();
    }

    [Fact]
    public async Task RequestAsync_ReferenciaQueNoExiste_LanzaNoEncontrada()
    {
        await Should.ThrowAsync<ReferenciaNotFoundException>(() => Request(null, DOCUMENTO_TRANSPORTE));

        await NothingSavedNorNotified();
    }
}
