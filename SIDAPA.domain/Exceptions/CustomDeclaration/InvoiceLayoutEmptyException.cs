using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceLayoutEmptyException() : DomainException("El archivo no trae ninguna factura con número en la hoja Facturas.");
