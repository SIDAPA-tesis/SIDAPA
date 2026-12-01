using SIDAPA.domain.Enums.Core;
using SIDAPA.domain.Exceptions.CaseFile;
using SIDAPA.domain.Rules.CaseFile;
using SIDAPA.domain.Rules.Core;
using static SIDAPA.domain.Enums.Core.DocumentStatusEnum;
using static SIDAPA.domain.Enums.Core.DocumentTypeEnum;
using static SIDAPA.domain.Enums.Core.ReferenciaStatusEnum;

namespace SIDAPA.domain.test.Rules.CaseFile;

/// <summary>
/// Pruebas de <see cref="DocumentRequestRule"/>: qué se le puede pedir al cliente y el aviso con la lista (SCRUM-58 · HU-04),
/// cuándo se atiende una solicitud y cuándo regresa a revisión (SCRUM-64 · HU-05).
/// </summary>
public class DocumentRequestRuleTests
{
    [Fact]
    public void EnsureCanAttend_SolicitudAbiertaYReferenciaEnEspera_NoLanza()
    {
        Should.NotThrow(() => DocumentRequestRule.EnsureCanAttend(EN_ESPERA_DE_DOCUMENTOS, alreadyAttended: false));
    }

    [Fact]
    public void EnsureCanAttend_SolicitudYaAtendida_Lanza()
    {
        Should.Throw<DocumentRequestAlreadyAttendedException>(() =>
            DocumentRequestRule.EnsureCanAttend(EN_ESPERA_DE_DOCUMENTOS, alreadyAttended: true));
    }

    [Fact]
    public void EnsureCanAttend_YaAtendidaYReferenciaEnOtroEstatus_GanaYaAtendida()
    {
        // el cliente que subió el último documento y recarga la página ve "ya lo recibimos", no "ya no espera documentos"
        Should.Throw<DocumentRequestAlreadyAttendedException>(() =>
            DocumentRequestRule.EnsureCanAttend(EN_REVISION, alreadyAttended: true));
    }

    [Theory]
    [InlineData(RECIBIDA)]
    [InlineData(EN_REVISION)]
    [InlineData(EXPEDIENTE_COMPLETO)]
    [InlineData(CERRADO)]
    public void EnsureCanAttend_ReferenciaQueNoEsperaDocumentos_Lanza(ReferenciaStatusEnum status)
    {
        Should.Throw<ReferenciaNotAwaitingDocumentsException>(() =>
            DocumentRequestRule.EnsureCanAttend(status, alreadyAttended: false));
    }

    [Theory]
    [InlineData(0, true)]    // ya no queda ninguna: regresa a revisión
    [InlineData(1, false)]
    [InlineData(3, false)]
    public void ShouldReturnToReview_SoloCuandoNoQuedanAbiertas(int openRequests, bool expected)
    {
        DocumentRequestRule.ShouldReturnToReview(openRequests).ShouldBe(expected);
    }

    [Fact]
    public void ShouldReturnToReview_ConteoNegativo_Lanza()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => DocumentRequestRule.ShouldReturnToReview(-1));
    }

    // ------------------------------------------------------------------ HU-04 · pedir documentos (SCRUM-58)

    private const string Numero = "R-000007";

    [Theory]
    [InlineData(FALTANTE, true)]
    [InlineData(ERROR, true)]
    [InlineData(RECIBIDO, false)]
    [InlineData(CORRECTO, false)]
    public void CanBeRequested_SoloLoQueFaltaOVieneMal(DocumentStatusEnum status, bool expected) =>
        DocumentRequestRule.CanBeRequested(status).ShouldBe(expected);

    [Fact]
    public void EnsureCanRequest_SinSeleccion_Lanza() =>
        Should.Throw<NoDocumentsSelectedException>(() =>
            DocumentRequestRule.EnsureCanRequest([], [(DOCUMENTO_TRANSPORTE, FALTANTE)]));

    [Fact]
    public void EnsureCanRequest_UnoDeVariosYaLlego_Lanza() =>
        Should.Throw<DocumentNotRequestableException>(() =>
            DocumentRequestRule.EnsureCanRequest([DOCUMENTO_TRANSPORTE, LISTA_EMPAQUE],
                [(DOCUMENTO_TRANSPORTE, FALTANTE), (LISTA_EMPAQUE, RECIBIDO)]));

    [Fact]
    public void EnsureCanRequest_TodosFaltanOVienenMal_NoLanza() =>
        Should.NotThrow(() => DocumentRequestRule.EnsureCanRequest([DOCUMENTO_TRANSPORTE, LISTA_EMPAQUE],
            [(DOCUMENTO_TRANSPORTE, FALTANTE), (LISTA_EMPAQUE, ERROR), (FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR, CORRECTO)]));

    [Fact]
    public void ClientMessage_SinNota_SoloLaLista() =>
        DocumentRequestRule.ClientMessage(Numero, ["B/L", "Lista de empaque"], null)
            .ShouldBe("Necesitamos estos documentos de tu referencia R-000007:\n- B/L\n- Lista de empaque");

    [Fact]
    public void ClientMessage_NotaQueNoCabe_DejaLaListaCompletaYRemiteAlPanel()
    {
        var names = new[] { "Documento de Transporte (B/L, Guía Aérea o Carta Porte)", "Lista de Empaque (Packing List)" };

        var message = DocumentRequestRule.ClientMessage(Numero, names, new string('x', DocumentRequestRule.MaxNoteLength + 200));

        message.Length.ShouldBeLessThanOrEqualTo(NotificationRule.MaxMessageLength);
        message.ShouldContain($"- {names[0]}\n- {names[1]}");
        message.ShouldEndWith("La nota del Capturador está en SIDAPA.");
    }

    [Fact]
    public void ClientMessage_TodoElCatalogo_CabeYDiceCuantosMasHay()
    {
        // los 10 documentos de importación con su nombre real suman más de 500 caracteres
        var names = Enumerable.Range(1, 10).Select(i => $"Documento {i} con un nombre tan largo como los del catálogo real").ToList();

        var message = DocumentRequestRule.ClientMessage(Numero, names, "Nota");

        message.Length.ShouldBeLessThanOrEqualTo(NotificationRule.MaxMessageLength);
        message.ShouldContain($"- {names[0]}");
        message.ShouldMatch(@"- y \d+ más: revisa «Documentos que te pedimos» en SIDAPA\.$");
    }
}
