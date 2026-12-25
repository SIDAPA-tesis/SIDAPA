using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceAlreadyConfirmedException() : DomainException("La factura ya está confirmada: sus datos no se pueden cambiar.");
