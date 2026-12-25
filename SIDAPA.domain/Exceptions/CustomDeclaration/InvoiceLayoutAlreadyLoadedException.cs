using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceLayoutAlreadyLoadedException() : DomainException("Todas las facturas de este archivo ya están cargadas en la referencia.");
