using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceReaderUnavailableException()
    : DomainException("El lector de facturas no está disponible. No se cargó nada: intenta de nuevo en unos minutos.");
