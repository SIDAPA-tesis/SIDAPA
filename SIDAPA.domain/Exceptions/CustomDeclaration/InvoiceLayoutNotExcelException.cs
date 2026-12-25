using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

public class InvoiceLayoutNotExcelException() : DomainException("El layout de facturas debe ser un archivo de Excel (.xlsx o .xls).");
