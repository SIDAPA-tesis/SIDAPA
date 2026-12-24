using SIDAPA.application.DTOs.CustomDeclaration.Invoices;

namespace SIDAPA.application.Interface.CustomDeclaration.Invoices;

public interface IExpectedInvoiceProvider
{
    IReadOnlyList<ExpectedInvoiceDto> GetAll();
}
