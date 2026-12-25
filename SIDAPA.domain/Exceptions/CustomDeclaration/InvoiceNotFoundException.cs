using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceNotFoundException() : DomainException("No se encontró la factura leída de este documento.");
