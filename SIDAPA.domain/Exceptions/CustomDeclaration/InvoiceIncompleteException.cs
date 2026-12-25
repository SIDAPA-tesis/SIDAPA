using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceIncompleteException(string reason) : DomainException($"No se puede confirmar: {reason}.");
