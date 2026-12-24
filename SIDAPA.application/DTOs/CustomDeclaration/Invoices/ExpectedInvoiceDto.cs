using SIDAPA.domain.Entities.CustomDeclaration.Operative;

namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <summary>Una factura del juego de prueba con los valores que debe tener ya leída.</summary>
public record ExpectedInvoiceDto(string FileName, InvoiceEntity Invoice);
