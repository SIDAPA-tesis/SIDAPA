using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceLineNotFoundException() : DomainException("Ese renglón no es de esta factura.");
