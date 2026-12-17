namespace OficinaEmpleo.Core;

public enum AuthMethod
{
    CertificadoDigital,
    DniElectronico,
    ClavePin,
    UsuarioPassword
}

public sealed record AuthConfig
{
    public AuthMethod Method { get; init; } = AuthMethod.UsuarioPassword;
    // Usuario/contraseña
    public string? Username { get; init; }
    public string? Password { get; init; }
    // Certificado digital (PFX/P12) - Camerfirma, FNMT, etc.
    public string? CertificatePath { get; init; }
    public string? CertificatePassword { get; init; }
    // DNIe (PKCS#11)
    public string? DniePkcs11LibraryPath { get; init; }
    public string? DniePin { get; init; }
    public int? DnieSlot { get; init; }
    // Cl@ve PIN
    public string? ClavePinCode { get; init; }
    public string? ClavePinFixed { get; init; } // PIN fijo de la app Cl@ve PIN (si aplica)
}

public sealed record OficinaEmpleoOptions
{
    // Base de la Oficina Virtual de Empleo de la Comunidad de Madrid.
    // Por defecto apuntamos al portal público conocido; puede sobreescribirse por configuración.
    public string BaseUrl { get; init; } = "https://www.comunidad.madrid/servicios/empleo/oficina-virtual-empleo";
    // Endpoint de autenticación (configurable porque el portal puede cambiar).
    public string LoginPath { get; init; } = "/login";
    public string RenewDemandPath { get; init; } = "/demanda/renovar";
    public string DemandStatusPath { get; init; } = "/demanda/estado";
    public string AppointmentsPath { get; init; } = "/citas";
    public string PersonalDataPath { get; init; } = "/datos-personales";
    public string DocumentsPath { get; init; } = "/documentos";
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
    // Modo simulación: no hace llamadas reales, útil para pruebas y demostración.
    public bool DryRun { get; init; } = false;
    public string? UserAgent { get; init; } = "OficinaEmpleoClient/1.0 (+https://github.com/ofviremp-mad/sc_ofviremp_mad)";
}

public sealed record OperationResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public string? Details { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public Dictionary<string, string> Data { get; init; } = new();

    public static OperationResult Ok(string message, Dictionary<string, string>? data = null, string? details = null)
        => new() { Success = true, Message = message, Data = data ?? new(), Details = details };

    public static OperationResult Fail(string message, string? details = null)
        => new() { Success = false, Message = message, Details = details };
}

public sealed record DemandStatus
{
    public bool IsActive { get; init; }
    public DateOnly? LastRenewalDate { get; init; }
    public DateOnly? NextRenewalDate { get; init; }
    public string? Office { get; init; }
    public string? Situation { get; init; }
    public string RawSummary { get; init; } = "";
}

public sealed record AppointmentRequest
{
    public string Office { get; init; } = "";
    public DateOnly PreferredDate { get; init; }
    public string Procedure { get; init; } = "Atención demanda";
    public string? Notes { get; init; }
}

public sealed record PersonalDataUpdate
{
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public string? Address { get; init; }
    public string? PostalCode { get; init; }
    public string? Municipality { get; init; }
}
