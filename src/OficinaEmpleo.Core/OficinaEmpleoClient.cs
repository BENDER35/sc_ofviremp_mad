using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace OficinaEmpleo.Core;

/// <summary>
/// Cliente HTTP para la Oficina Virtual de Empleo de la Comunidad de Madrid.
/// Soporta autenticación por certificado digital (PFX/Camerfirma/FNMT), DNIe (vía almacén o PFX/PKCS#11),
/// Cl@ve PIN y usuario/contraseña.
/// 
/// Nota: Los endpoints reales de la sede pueden variar. Las rutas son configurables mediante <see cref="OficinaEmpleoOptions"/>.
/// El modo DryRun permite probar el flujo sin realizar llamadas reales.
/// </summary>
public sealed class OficinaEmpleoClient : IOficinaEmpleoClient
{
    private readonly OficinaEmpleoOptions _options;
    private readonly HttpClient _http;
    private readonly HttpClientHandler _handler;
    private readonly bool _ownsHttp;
    private bool _loggedIn;
    private AuthMethod? _authMethod;

    public OficinaEmpleoClient(OficinaEmpleoOptions? options = null)
    {
        _options = options ?? new OficinaEmpleoOptions();
        _handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            UseCookies = true,
            CookieContainer = new CookieContainer(),
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        _http = new HttpClient(_handler) { Timeout = _options.Timeout };
        if (!string.IsNullOrWhiteSpace(_options.UserAgent))
            _http.DefaultRequestHeaders.UserAgent.ParseAdd(_options.UserAgent);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json", 0.9));
        _ownsHttp = true;
    }

    // Constructor para pruebas con handler personalizado
    internal OficinaEmpleoClient(OficinaEmpleoOptions options, HttpMessageHandler handler)
    {
        _options = options;
        _handler = new HttpClientHandler(); // no usado
        _http = new HttpClient(handler) { Timeout = options.Timeout };
        _ownsHttp = true;
    }

    public bool IsLoggedIn => _loggedIn;
    public AuthMethod? CurrentAuthMethod => _authMethod;

    public async Task<OperationResult> LoginAsync(AuthConfig auth, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(auth);
        if (_options.DryRun)
        {
            var validation = ValidateAuth(auth);
            if (!validation.Success) return validation;
            _loggedIn = true;
            _authMethod = auth.Method;
            return OperationResult.Ok($"[DRY-RUN] Inicio de sesión simulado correctamente ({auth.Method}).",
                new Dictionary<string, string> { ["method"] = auth.Method.ToString(), ["user"] = auth.Username ?? "(cert/dnie/clave)" });
        }

        try
        {
            return auth.Method switch
            {
                AuthMethod.UsuarioPassword => await LoginWithPasswordAsync(auth, ct),
                AuthMethod.CertificadoDigital => await LoginWithCertificateAsync(auth, ct),
                AuthMethod.DniElectronico => await LoginWithDnieAsync(auth, ct),
                AuthMethod.ClavePin => await LoginWithClavePinAsync(auth, ct),
                _ => OperationResult.Fail($"Método de autenticación no soportado: {auth.Method}")
            };
        }
        catch (TaskCanceledException)
        {
            return OperationResult.Fail("La solicitud de inicio de sesión excedió el tiempo de espera.");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("Error durante el inicio de sesión.", ex.Message);
        }
    }

    private async Task<OperationResult> LoginWithPasswordAsync(AuthConfig auth, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(auth.Username) || string.IsNullOrWhiteSpace(auth.Password))
            return OperationResult.Fail("Usuario y contraseña son obligatorios para el método UsuarioPassword.");

        var url = BuildUrl(_options.LoginPath);
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["username"] = auth.Username!,
            ["password"] = auth.Password!,
            ["method"] = "password"
        });

        var response = await _http.PostAsync(url, form, ct);
        return await InterpretLoginResponse(response, AuthMethod.UsuarioPassword, auth.Username, ct);
    }

    private async Task<OperationResult> LoginWithCertificateAsync(AuthConfig auth, CancellationToken ct)
    {
        var certResult = AttachCertificate(auth.CertificatePath, auth.CertificatePassword);
        if (!certResult.Success) return certResult;

        var url = BuildUrl(_options.LoginPath);
        // Para certificado, normalmente la autenticación es por mTLS/handshake o un endpoint que requiere el cert cliente.
        // Hacemos una petición GET al endpoint de login para disparar la negociación.
        var response = await _http.GetAsync(url, ct);
        var result = await InterpretLoginResponse(response, AuthMethod.CertificadoDigital, certResult.Data.GetValueOrDefault("subject"), ct);
        if (result.Success) result = result with { Details = (result.Details ?? "") + " | " + certResult.Message };
        return result;
    }

    private async Task<OperationResult> LoginWithDnieAsync(AuthConfig auth, CancellationToken ct)
    {
        // Soporte DNIe: 1) certificado en almacén/PFX proporcionado explícitamente 2) PKCS#11 (indicamos ruta; la carga real depende del SO)
        if (!string.IsNullOrWhiteSpace(auth.CertificatePath))
        {
            var certResult = AttachCertificate(auth.CertificatePath, auth.CertificatePassword);
            if (!certResult.Success) return certResult;
            var url = BuildUrl(_options.LoginPath);
            var response = await _http.GetAsync(url, ct);
            return await InterpretLoginResponse(response, AuthMethod.DniElectronico, certResult.Data.GetValueOrDefault("subject"), ct);
        }

        if (!string.IsNullOrWhiteSpace(auth.DniePkcs11LibraryPath))
        {
            // La integración PKCS#11 nativa requiere un proveedor específico del sistema.
            // Exponemos una comprobación y guía de configuración segura.
            if (!File.Exists(auth.DniePkcs11LibraryPath))
                return OperationResult.Fail($"No se encontró la librería PKCS#11 del DNIe: {auth.DniePkcs11LibraryPath}");
            if (string.IsNullOrWhiteSpace(auth.DniePin))
                return OperationResult.Fail("El PIN del DNIe es obligatorio cuando se usa PKCS#11.");

            // Intento de usar el certificado del almacén del sistema si está disponible (Windows/macOS con middleware instalado).
            var storeCert = FindDnieLikeCertificate();
            if (storeCert != null)
            {
                _handler.ClientCertificates.Add(storeCert);
                var url = BuildUrl(_options.LoginPath);
                var response = await _http.GetAsync(url, ct);
                return await InterpretLoginResponse(response, AuthMethod.DniElectronico, storeCert.Subject, ct);
            }

            return OperationResult.Fail(
                "Se detectó la librería PKCS#11 pero no se pudo cargar el certificado del DNIe automáticamente en este entorno.",
                "En Windows, use el middleware oficial del DNIe y seleccione el certificado del almacén, o exporte un PFX compatible. " +
                "En macOS/Linux, configure el módulo PKCS#11 en el almacén del sistema o proporcione un certificado cliente. " +
                "Ruta PKCS#11: " + auth.DniePkcs11LibraryPath);
        }

        return OperationResult.Fail("Para DNIe proporcione CertificatePath (PFX) o DniePkcs11LibraryPath + DniePin.");
    }

    private async Task<OperationResult> LoginWithClavePinAsync(AuthConfig auth, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(auth.ClavePinCode))
            return OperationResult.Fail("El código PIN de Cl@ve es obligatorio.");

        // Flujo simplificado: el portal real de Cl@ve redirige a la sede Cl@ve. Modelamos una petición configurable.
        var url = BuildUrl(_options.LoginPath);
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["method"] = "clave-pin",
            ["pin"] = auth.ClavePinCode!,
            ["fixedPin"] = auth.ClavePinFixed ?? string.Empty
        });
        var response = await _http.PostAsync(url, form, ct);
        return await InterpretLoginResponse(response, AuthMethod.ClavePin, "clave-pin", ct);
    }

    private OperationResult AttachCertificate(string? path, string? password)
    {
        if (string.IsNullOrWhiteSpace(path))
            return OperationResult.Fail("La ruta del certificado (.pfx/.p12) es obligatoria.");
        try
        {
            var cert = CertificateLoader.LoadFromPfx(path, password);
            if (cert.NotAfter < DateTime.Now)
                return OperationResult.Fail($"El certificado ha caducado ({cert.NotAfter:yyyy-MM-dd}).", CertificateLoader.Describe(cert));
            _handler.ClientCertificates.Add(cert);
            return OperationResult.Ok("Certificado cliente cargado.", new Dictionary<string, string>
            {
                ["subject"] = cert.Subject,
                ["issuer"] = cert.Issuer,
                ["thumbprint"] = cert.Thumbprint,
                ["notAfter"] = cert.NotAfter.ToString("O")
            });
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("No se pudo cargar el certificado.", ex.Message);
        }
    }

    private static X509Certificate2? FindDnieLikeCertificate()
    {
        try
        {
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);
            var candidates = store.Certificates.Cast<X509Certificate2>()
                .Where(c => c.HasPrivateKey && c.NotAfter > DateTime.Now)
                .Where(c => (c.Subject + " " + c.Issuer).Contains("DNI", StringComparison.OrdinalIgnoreCase)
                         || c.Issuer.Contains("AC DNIE", StringComparison.OrdinalIgnoreCase)
                         || c.Issuer.Contains("DIRECCION GENERAL DE LA POLICIA", StringComparison.OrdinalIgnoreCase));
            return candidates.FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private async Task<OperationResult> InterpretLoginResponse(HttpResponseMessage response, AuthMethod method, string? user, CancellationToken ct)
    {
        var body = await SafeReadBodyAsync(response, ct);
        if (response.IsSuccessStatusCode)
        {
            _loggedIn = true;
            _authMethod = method;
            return OperationResult.Ok("Inicio de sesión realizado correctamente.",
                new Dictionary<string, string> { ["method"] = method.ToString(), ["user"] = user ?? "", ["statusCode"] = ((int)response.StatusCode).ToString() },
                TrimBody(body));
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return OperationResult.Fail("Credenciales o certificado rechazados por el portal.", $"HTTP {(int)response.StatusCode}. {TrimBody(body)}");

        return OperationResult.Fail($"El portal respondió con un error (HTTP {(int)response.StatusCode}).", TrimBody(body));
    }

    public async Task<OperationResult> RenewDemandAsync(CancellationToken ct = default)
    {
        if (!EnsureLoggedIn(out var fail)) return fail;
        if (_options.DryRun)
            return OperationResult.Ok("[DRY-RUN] Demanda renovada (simulación).", new Dictionary<string, string> { ["action"] = "renovar", ["date"] = DateTimeOffset.Now.ToString("O") });

        return await PostActionAsync(_options.RenewDemandPath, new Dictionary<string, string> { ["action"] = "renovar" }, "Demanda renovada correctamente.", ct);
    }

    public async Task<OperationResult> GetDemandStatusAsync(CancellationToken ct = default)
    {
        if (!EnsureLoggedIn(out var fail)) return fail;
        if (_options.DryRun)
        {
            var sample = new DemandStatus
            {
                IsActive = true,
                LastRenewalDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-30)),
                NextRenewalDate = DateOnly.FromDateTime(DateTime.Today.AddDays(60)),
                Office = "Oficina de Empleo de ejemplo (Madrid)",
                Situation = "Alta - Demandante en mejora de empleo (simulación)",
                RawSummary = "Estado simulado en modo DRY-RUN."
            };
            return OperationResult.Ok("[DRY-RUN] Estado de la demanda obtenido (simulación).",
                new Dictionary<string, string>
                {
                    ["active"] = sample.IsActive.ToString(),
                    ["lastRenewal"] = sample.LastRenewalDate?.ToString("yyyy-MM-dd") ?? "",
                    ["nextRenewal"] = sample.NextRenewalDate?.ToString("yyyy-MM-dd") ?? "",
                    ["office"] = sample.Office ?? "",
                    ["situation"] = sample.Situation ?? ""
                }, sample.RawSummary);
        }

        return await GetActionAsync(_options.DemandStatusPath, "Estado de la demanda obtenido.", ct);
    }

    public async Task<OperationResult> GetAppointmentsAsync(CancellationToken ct = default)
    {
        if (!EnsureLoggedIn(out var fail)) return fail;
        if (_options.DryRun)
            return OperationResult.Ok("[DRY-RUN] Citas obtenidas (simulación).", new Dictionary<string, string> { ["appointments"] = "0", ["note"] = "No hay citas programadas (simulación)." });
        return await GetActionAsync(_options.AppointmentsPath, "Citas obtenidas.", ct);
    }

    public async Task<OperationResult> RequestAppointmentAsync(AppointmentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!EnsureLoggedIn(out var fail)) return fail;
        if (string.IsNullOrWhiteSpace(request.Office)) return OperationResult.Fail("La oficina es obligatoria para solicitar cita.");
        if (_options.DryRun)
            return OperationResult.Ok("[DRY-RUN] Cita solicitada (simulación).", new Dictionary<string, string>
            {
                ["office"] = request.Office,
                ["date"] = request.PreferredDate.ToString("yyyy-MM-dd"),
                ["procedure"] = request.Procedure
            });

        return await PostActionAsync(_options.AppointmentsPath, new Dictionary<string, string>
        {
            ["office"] = request.Office,
            ["date"] = request.PreferredDate.ToString("yyyy-MM-dd"),
            ["procedure"] = request.Procedure,
            ["notes"] = request.Notes ?? ""
        }, "Cita solicitada correctamente.", ct);
    }

    public async Task<OperationResult> UpdatePersonalDataAsync(PersonalDataUpdate update, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (!EnsureLoggedIn(out var fail)) return fail;
        if (_options.DryRun)
            return OperationResult.Ok("[DRY-RUN] Datos personales actualizados (simulación).", ToDict(update));

        var payload = ToDict(update).Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        if (payload.Count == 0) return OperationResult.Fail("No se indicó ningún dato para actualizar.");
        return await PostActionAsync(_options.PersonalDataPath, payload, "Datos personales actualizados.", ct);
    }

    public async Task<OperationResult> ListDocumentsAsync(CancellationToken ct = default)
    {
        if (!EnsureLoggedIn(out var fail)) return fail;
        if (_options.DryRun)
            return OperationResult.Ok("[DRY-RUN] Documentos listados (simulación).", new Dictionary<string, string>
            {
                ["doc_1"] = "DARDE (tarjeta de demanda) - simulación.pdf",
                ["doc_2"] = "Certificado de periodos de inscripción - simulación.pdf"
            });
        return await GetActionAsync(_options.DocumentsPath, "Documentos obtenidos.", ct);
    }

    public async Task<OperationResult> DownloadDocumentAsync(string documentId, string destinationPath, CancellationToken ct = default)
    {
        if (!EnsureLoggedIn(out var fail)) return fail;
        if (string.IsNullOrWhiteSpace(documentId)) return OperationResult.Fail("El identificador del documento es obligatorio.");
        if (string.IsNullOrWhiteSpace(destinationPath)) return OperationResult.Fail("La ruta de destino es obligatoria.");

        if (_options.DryRun)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinationPath)) ?? ".");
            await File.WriteAllTextAsync(destinationPath, $"Documento simulado: {documentId}{Environment.NewLine}Generado: {DateTimeOffset.Now:O}{Environment.NewLine}", ct);
            return OperationResult.Ok("[DRY-RUN] Documento descargado (simulación).", new Dictionary<string, string> { ["documentId"] = documentId, ["path"] = Path.GetFullPath(destinationPath) });
        }

        var url = BuildUrl($"{_options.DocumentsPath.TrimEnd('/')}/{Uri.EscapeDataString(documentId)}");
        using var response = await _http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
            return OperationResult.Fail($"No se pudo descargar el documento (HTTP {(int)response.StatusCode}).");

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinationPath)) ?? ".");
        await using var fs = File.Create(destinationPath);
        await response.Content.CopyToAsync(fs, ct);
        return OperationResult.Ok("Documento descargado correctamente.", new Dictionary<string, string> { ["documentId"] = documentId, ["path"] = Path.GetFullPath(destinationPath) });
    }

    public async Task<OperationResult> LogoutAsync(CancellationToken ct = default)
    {
        if (_options.DryRun)
        {
            _loggedIn = false;
            _authMethod = null;
            return OperationResult.Ok("[DRY-RUN] Sesión cerrada (simulación).");
        }

        // Intento best-effort de logout
        try
        {
            var url = BuildUrl("/logout");
            await _http.GetAsync(url, ct);
        }
        catch { /* best-effort */ }

        _loggedIn = false;
        _authMethod = null;
        return OperationResult.Ok("Sesión cerrada.");
    }

    private async Task<OperationResult> GetActionAsync(string path, string okMessage, CancellationToken ct)
    {
        try
        {
            var response = await _http.GetAsync(BuildUrl(path), ct);
            var body = await SafeReadBodyAsync(response, ct);
            if (response.IsSuccessStatusCode)
                return OperationResult.Ok(okMessage, new Dictionary<string, string> { ["statusCode"] = ((int)response.StatusCode).ToString(), ["url"] = BuildUrl(path) }, TrimBody(body));
            return OperationResult.Fail($"Error en la operación (HTTP {(int)response.StatusCode}).", TrimBody(body));
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("Error de comunicación con el portal.", ex.Message);
        }
    }

    private async Task<OperationResult> PostActionAsync(string path, Dictionary<string, string> payload, string okMessage, CancellationToken ct)
    {
        try
        {
            var response = await _http.PostAsync(BuildUrl(path), new FormUrlEncodedContent(payload), ct);
            var body = await SafeReadBodyAsync(response, ct);
            if (response.IsSuccessStatusCode)
                return OperationResult.Ok(okMessage, new Dictionary<string, string>(payload) { ["statusCode"] = ((int)response.StatusCode).ToString() }, TrimBody(body));
            return OperationResult.Fail($"Error en la operación (HTTP {(int)response.StatusCode}).", TrimBody(body));
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("Error de comunicación con el portal.", ex.Message);
        }
    }

    private bool EnsureLoggedIn(out OperationResult fail)
    {
        if (_loggedIn) { fail = OperationResult.Ok(""); return true; }
        fail = OperationResult.Fail("Debe iniciar sesión antes de realizar esta operación.");
        return false;
    }

    private string BuildUrl(string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out var abs)) return abs.ToString();
        var baseUri = new Uri(_options.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
        return new Uri(baseUri, path.TrimStart('/')).ToString();
    }

    private static async Task<string> SafeReadBodyAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var s = await response.Content.ReadAsStringAsync(ct);
            return s ?? string.Empty;
        }
        catch { return string.Empty; }
    }

    private static string TrimBody(string body)
    {
        if (string.IsNullOrEmpty(body)) return string.Empty;
        var clean = body.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return clean.Length <= 500 ? clean : clean[..500] + "...";
    }

    private static Dictionary<string, string> ToDict(PersonalDataUpdate u) => new()
    {
        ["email"] = u.Email ?? "",
        ["phone"] = u.Phone ?? "",
        ["address"] = u.Address ?? "",
        ["postalCode"] = u.PostalCode ?? "",
        ["municipality"] = u.Municipality ?? ""
    };

    internal static OperationResult ValidateAuth(AuthConfig auth)
    {
        return auth.Method switch
        {
            AuthMethod.UsuarioPassword when string.IsNullOrWhiteSpace(auth.Username) || string.IsNullOrWhiteSpace(auth.Password)
                => OperationResult.Fail("Usuario y contraseña son obligatorios."),
            AuthMethod.CertificadoDigital when string.IsNullOrWhiteSpace(auth.CertificatePath)
                => OperationResult.Fail("La ruta del certificado es obligatoria."),
            AuthMethod.DniElectronico when string.IsNullOrWhiteSpace(auth.CertificatePath) && string.IsNullOrWhiteSpace(auth.DniePkcs11LibraryPath)
                => OperationResult.Fail("Debe indicar certificado del DNIe o librería PKCS#11."),
            AuthMethod.ClavePin when string.IsNullOrWhiteSpace(auth.ClavePinCode)
                => OperationResult.Fail("El código PIN de Cl@ve es obligatorio."),
            _ => OperationResult.Ok("Configuración de autenticación válida.")
        };
    }

    public ValueTask DisposeAsync()
    {
        if (_ownsHttp) _http.Dispose();
        return ValueTask.CompletedTask;
    }
}
