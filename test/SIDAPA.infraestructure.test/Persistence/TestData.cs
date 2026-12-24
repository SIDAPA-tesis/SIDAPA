using Microsoft.EntityFrameworkCore;
using SIDAPA.domain.Entities.Core.Operative;
using SIDAPA.domain.Entities.CustomDeclaration.Catalogs;
using SIDAPA.domain.Entities.CustomDeclaration.Operative;
using SIDAPA.domain.Enums.Core;
using SIDAPA.infraestructure.Persistence;

namespace SIDAPA.infraestructure.test.Persistence;

/// <summary>
/// Crea filas mínimas y válidas en la base de Testcontainers. Todo lleva un sufijo único para que las
/// pruebas no choquen entre sí aunque compartan la base (correos, RFC y números de referencia son únicos).
/// </summary>
public static class TestData
{
    // 10 caracteres hexadecimales: caben en el RFC (13) y en el número de referencia (20).
    private static string Unique() => Guid.NewGuid().ToString("N")[..10];

    public static async Task<UserEntity> UserAsync(SidapaDbContext context, RolesEnum role = RolesEnum.CAPTURADOR,
        int? clientId = null, bool isActive = true)
    {
        var user = new UserEntity
        {
            Name = "Usuario de prueba",
            Email = $"usuario-{Unique()}@sidapa.test",
            PasswordHash = "hash-no-usado",
            RoleId = (short)role,
            ClientId = clientId,
            IsActive = isActive
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    public static async Task<ClientEntity> ClientAsync(SidapaDbContext context)
    {
        var suffix = Unique();
        var client = new ClientEntity
        {
            Rfc = $"T{suffix}",
            BusinessName = $"Cliente de prueba {suffix}",
            Address = "Domicilio de prueba",
            NotificationEmail = $"cliente-{suffix}@sidapa.test"
        };
        context.Clients.Add(client);
        await context.SaveChangesAsync();
        return client;
    }

    /// <summary>Referencia de importación en la aduana 470 (AICM, sembrada por la migración AvisoArribo).</summary>
    public static async Task<ReferenciaEntity> ReferenciaAsync(SidapaDbContext context, int clientId,
        ReferenciaStatusEnum status = ReferenciaStatusEnum.RECIBIDA, OperationTypeEnum operation = OperationTypeEnum.IMPORTACION)
    {
        var referencia = new ReferenciaEntity
        {
            ReferenciaNumber = $"T-{Unique()}",
            ClientId = clientId,
            OperationTypeCode = (short)operation,
            AduanaCode = "470",
            StatusId = (short)status,
            CreatedAt = new DateTime(2026, 11, 23, 10, 0, 0)
        };
        context.Referencias.Add(referencia);
        await context.SaveChangesAsync();
        return referencia;
    }

    /// <summary>Documento ya recibido (fila en ope_documento; no sube nada al bucket).</summary>
    public static async Task<DocumentEntity> DocumentAsync(SidapaDbContext context, int referenciaId, int userId,
        DocumentTypeEnum type = DocumentTypeEnum.FACTURA_COMERCIAL_CFDI_COMERCIO_EXTERIOR)
    {
        var suffix = Unique();
        var document = new DocumentEntity
        {
            ReferenciaId = referenciaId,
            DocumentTypeId = (short)type,
            FileName = $"documento-{suffix}.pdf",
            BucketPath = $"referencias/{referenciaId}/documento-{suffix}.pdf",
            SizeInBytes = 1024,
            Status = nameof(DocumentStatusEnum.RECIBIDO),
            UploadedByUserId = userId,
            UploadedAt = new DateTime(2026, 11, 23, 10, 5, 0)
        };
        context.Documents.Add(document);
        await context.SaveChangesAsync();
        return document;
    }

    /// <summary>Solicitud de documento faltante (ope_solicitud_documento), abierta salvo que se diga lo contrario.</summary>
    public static async Task<DocumentRequestEntity> DocumentRequestAsync(SidapaDbContext context, int referenciaId,
        int capturadorId, DocumentTypeEnum type = DocumentTypeEnum.DOCUMENTO_TRANSPORTE, DateTime? attendedAt = null)
    {
        var request = new DocumentRequestEntity
        {
            ReferenciaId = referenciaId,
            DocumentTypeId = (short)type,
            Note = "Nota de prueba",
            RequestedByUserId = capturadorId,
            RequestedAt = new DateTime(2026, 11, 23, 11, 0, 0),
            AttendedAt = attendedAt
        };
        context.DocumentRequests.Add(request);
        await context.SaveChangesAsync();
        return request;
    }

    /// <summary>Registro previo en ope_bitacora_estatus.</summary>
    public static async Task<StatusHistoryEntity> StatusHistoryAsync(SidapaDbContext context, int referenciaId,
        int userId, ReferenciaStatusEnum status = ReferenciaStatusEnum.RECIBIDA)
    {
        var history = new StatusHistoryEntity
        {
            ReferenciaId = referenciaId,
            StatusId = (short)status,
            UserId = userId,
            ChangedAt = new DateTime(2026, 11, 23, 10, 0, 0),
            Comment = "Registro de prueba"
        };
        context.StatusHistories.Add(history);
        await context.SaveChangesAsync();
        return history;
    }

    /// <summary>
    /// Factura de importación (USD, FOB) con un renglón, de un proveedor nuevo. Los catálogos que usa (moneda,
    /// incoterm, unidad y país) no vienen en las migraciones: se crean aquí la primera vez.
    /// </summary>
    public static async Task<InvoiceEntity> InvoiceAsync(SidapaDbContext context, int referenciaId)
    {
        await EnsureInvoiceCatalogsAsync(context);
        var suffix = Unique();
        var supplier = new SupplierEntity { Name = $"Proveedor {suffix}", TaxId = suffix, Address = "Paris", CountryCode = "FRA" };
        context.Suppliers.Add(supplier);
        await context.SaveChangesAsync();

        var invoice = new InvoiceEntity
        {
            ReferenciaId = referenciaId,
            SupplierId = supplier.Id,
            InvoiceNumber = $"F-{suffix}",
            InvoiceDate = new DateOnly(2026, 11, 28),
            CurrencyCode = "USD",
            IncotermCode = "FOB",
            ValueInCurrency = 1255.00m,
            ReadSource = "OCR",
            Lines =
            [
                new InvoiceLineEntity
                {
                    PartNumber = "SIS-001",
                    Description = "Crema hidratante",
                    Quantity = 10m,
                    UnitCode = "6",
                    UnitPrice = 125.50m,
                    Amount = 1255.00m,
                    OriginCountryCode = "FRA",
                    Confidence = 96m
                }
            ]
        };
        context.Invoices.Add(invoice);
        await context.SaveChangesAsync();
        return invoice;
    }

    private static async Task EnsureInvoiceCatalogsAsync(SidapaDbContext context)
    {
        if (!await context.Currencies.AnyAsync(x => x.Code == "USD"))
            context.Currencies.Add(new CurrencyEntity { Code = "USD", Name = "Dólar estadounidense", IsActive = true });
        if (!await context.Incoterms.AnyAsync(x => x.Code == "FOB"))
            context.Incoterms.Add(new IncotermEntity { Code = "FOB", Description = "Libre a bordo", Group = "F", IsActive = true });
        if (!await context.UnitsOfMeasure.AnyAsync(x => x.Code == "6"))
            context.UnitsOfMeasure.Add(new UnitOfMeasureEntity { Code = "6", Description = "Pieza", IsActive = true });
        if (!await context.Countries.AnyAsync(x => x.Code == "FRA"))
            context.Countries.Add(new CountryEntity { Code = "FRA", FiiiCode = "FR", Name = "Francia", IsActive = true });
        await context.SaveChangesAsync();
    }
}
