using SIDAPA.domain.Exceptions.CoreException;

namespace SIDAPA.domain.Exceptions.CaseFile;

/// <summary>El documento no está en la lista de verificación, o ya llegó (por revisar) o ya está correcto.</summary>
public class DocumentNotRequestableException()
    : DomainException("Solo se pueden pedir documentos de la lista de verificación que estén Faltantes o Con error. Recarga la página: alguien pudo haberlos cambiado.");
