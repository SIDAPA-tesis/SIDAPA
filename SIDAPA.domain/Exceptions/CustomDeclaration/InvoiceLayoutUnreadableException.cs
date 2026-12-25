using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CustomDeclaration;

/// <param name="reason">Motivo que da sidapa-reader, ya redactado para el Capturador.</param>
public class InvoiceLayoutUnreadableException(string reason) : DomainException(reason);
