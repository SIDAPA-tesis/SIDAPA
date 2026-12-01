using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CaseFile;

public class NoDocumentsSelectedException()
    : DomainException("Selecciona al menos un documento para pedírselo al cliente.");
