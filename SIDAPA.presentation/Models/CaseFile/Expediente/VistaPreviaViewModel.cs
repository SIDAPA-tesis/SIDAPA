using SIDAPA.application.DTOs.CaseFile.Expediente;

namespace SIDAPA.presentation.Models.CaseFile.Expediente;

/// <param name="Mensaje">La confirmación de la última marca: con el diálogo abierto, la de la página queda tapada.</param>
public record VistaPreviaViewModel(DocumentPreviewDto Archivo, DocumentoRecibidoViewModel? Documento, string? Mensaje);
