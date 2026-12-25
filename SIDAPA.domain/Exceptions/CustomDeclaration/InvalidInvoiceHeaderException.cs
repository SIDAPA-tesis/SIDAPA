using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvalidInvoiceHeaderException(string message) : DomainException(message);
