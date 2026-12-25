namespace SIDAPA.application.DTOs.CustomDeclaration.Invoices;

/// <param name="Content">Debe permitir Seek: se lee, se valida y después se sube al bucket.</param>
public record LoadInvoiceLayoutDto(int ReferenciaId, string FileName, long SizeInBytes, Stream Content, int UserId);
