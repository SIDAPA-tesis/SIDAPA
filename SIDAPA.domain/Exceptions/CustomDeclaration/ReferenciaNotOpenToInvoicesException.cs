using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class ReferenciaNotOpenToInvoicesException()
    : DomainException("La referencia ya tiene sus facturas confirmadas: no se le pueden cargar más.");
