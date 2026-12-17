using OficinaEmpleo.Core;
using System.Text.Json;

namespace OficinaEmpleo.Cli;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var parsed = ArgParser.Parse(args);
            if (parsed.ShowHelp || args.Length == 0)
            {
                Console.WriteLine(ArgParser.HelpText);
                return 0;
            }

            if (parsed.ShowVersion)
            {
                Console.WriteLine("ofviremp 1.0.0");
                return 0;
            }

            var options = new OficinaEmpleoOptions
            {
                BaseUrl = parsed.BaseUrl ?? new OficinaEmpleoOptions().BaseUrl,
                LoginPath = parsed.LoginPath ?? new OficinaEmpleoOptions().LoginPath,
                DryRun = parsed.DryRun,
                Timeout = TimeSpan.FromSeconds(parsed.TimeoutSeconds)
            };

            var auth = new AuthConfig
            {
                Method = parsed.Method,
                Username = parsed.Username,
                Password = parsed.Password,
                CertificatePath = parsed.CertificatePath,
                CertificatePassword = parsed.CertificatePassword,
                DniePkcs11LibraryPath = parsed.DniePkcs11LibraryPath,
                DniePin = parsed.DniePin,
                ClavePinCode = parsed.ClavePinCode,
                ClavePinFixed = parsed.ClavePinFixed
            };

            await using var client = new OficinaEmpleoClient(options);

            // Permitir comandos que no requieren login
            if (parsed.Command == "list-certs")
            {
                var certs = CertificateLoader.ListPersonalCertificates();
                if (certs.Count == 0)
                {
                    Console.WriteLine("No se encontraron certificados personales con clave privada en el almacén del usuario.");
                    return 0;
                }
                foreach (var c in certs)
                {
                    Console.WriteLine($"- {c.Subject}");
                    Console.WriteLine($"  Emisor: {c.Issuer}");
                    Console.WriteLine($"  Huella: {c.Thumbprint}");
                    Console.WriteLine($"  Validez: {c.NotBefore:yyyy-MM-dd} .. {c.NotAfter:yyyy-MM-dd}");
                }
                return 0;
            }

            Console.WriteLine($"[ofviremp] Comando: {parsed.Command} | Método: {parsed.Method} | DryRun: {options.DryRun}");
            Console.WriteLine($"[ofviremp] Base URL: {options.BaseUrl}");

            var login = await client.LoginAsync(auth);
            PrintResult("login", login, parsed.Json);
            if (!login.Success) return 2;

            OperationResult result = parsed.Command switch
            {
                "login" => login,
                "status" => await client.GetDemandStatusAsync(),
                "renew" => await client.RenewDemandAsync(),
                "appointments" => await client.GetAppointmentsAsync(),
                "request-appointment" => await client.RequestAppointmentAsync(new AppointmentRequest
                {
                    Office = parsed.Office ?? "",
                    PreferredDate = DateOnly.TryParse(parsed.Date, out var d) ? d : DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                    Procedure = parsed.Procedure ?? "Atención demanda",
                    Notes = parsed.Notes
                }),
                "update-data" => await client.UpdatePersonalDataAsync(new PersonalDataUpdate
                {
                    Email = parsed.Email,
                    Phone = parsed.Phone,
                    Address = parsed.Address,
                    PostalCode = parsed.PostalCode,
                    Municipality = parsed.Municipality
                }),
                "list-docs" => await client.ListDocumentsAsync(),
                "download-doc" => await client.DownloadDocumentAsync(parsed.DocumentId ?? "", parsed.Output ?? "./documento.pdf"),
                "logout" => await client.LogoutAsync(),
                _ => OperationResult.Fail($"Comando no reconocido: {parsed.Command}. Use --help.")
            };

            // For login command we already printed; avoid double print
            if (parsed.Command != "login")
                PrintResult(parsed.Command, result, parsed.Json);

            // logout best-effort at end (unless command was logout or login-only)
            if (parsed.Command != "logout" && parsed.Command != "login")
            {
                var logout = await client.LogoutAsync();
                if (parsed.Verbose) PrintResult("logout", logout, parsed.Json);
            }

            return result.Success ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[ofviremp] Error inesperado: {ex.Message}");
            return 99;
        }
    }

    private static void PrintResult(string action, OperationResult result, bool json)
    {
        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { action, result.Success, result.Message, result.Details, result.Data, result.Timestamp },
                new JsonSerializerOptions { WriteIndented = true }));
            return;
        }

        var status = result.Success ? "OK" : "ERROR";
        Console.WriteLine($"[{status}] {action}: {result.Message}");
        if (!string.IsNullOrWhiteSpace(result.Details))
            Console.WriteLine($"  Detalle: {result.Details}");
        foreach (var kv in result.Data)
            Console.WriteLine($"  {kv.Key}: {kv.Value}");
    }
}

internal sealed class ArgParser
{
    public string Command { get; private set; } = "help";
    public AuthMethod Method { get; private set; } = AuthMethod.UsuarioPassword;
    public string? Username { get; private set; }
    public string? Password { get; private set; }
    public string? CertificatePath { get; private set; }
    public string? CertificatePassword { get; private set; }
    public string? DniePkcs11LibraryPath { get; private set; }
    public string? DniePin { get; private set; }
    public string? ClavePinCode { get; private set; }
    public string? ClavePinFixed { get; private set; }
    public string? BaseUrl { get; private set; }
    public string? LoginPath { get; private set; }
    public bool DryRun { get; private set; }
    public bool Json { get; private set; }
    public bool Verbose { get; private set; }
    public bool ShowHelp { get; private set; }
    public bool ShowVersion { get; private set; }
    public int TimeoutSeconds { get; private set; } = 30;
    // command-specific
    public string? Office { get; private set; }
    public string? Date { get; private set; }
    public string? Procedure { get; private set; }
    public string? Notes { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public string? PostalCode { get; private set; }
    public string? Municipality { get; private set; }
    public string? DocumentId { get; private set; }
    public string? Output { get; private set; }

    public static ArgParser Parse(string[] args)
    {
        var p = new ArgParser();
        var positionals = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (a)
            {
                case "--help" or "-h": p.ShowHelp = true; break;
                case "--version": p.ShowVersion = true; break;
                case "--dry-run": p.DryRun = true; break;
                case "--json": p.Json = true; break;
                case "--verbose" or "-v": p.Verbose = true; break;
                case "--method" or "-m": p.Method = ParseMethod(Next()); break;
                case "--username" or "-u": p.Username = Next(); break;
                case "--password" or "-p": p.Password = Next(); break;
                case "--cert": p.CertificatePath = Next(); break;
                case "--cert-password": p.CertificatePassword = Next(); break;
                case "--dnie-pkcs11": p.DniePkcs11LibraryPath = Next(); break;
                case "--dnie-pin": p.DniePin = Next(); break;
                case "--clave-pin": p.ClavePinCode = Next(); break;
                case "--clave-fixed": p.ClavePinFixed = Next(); break;
                case "--base-url": p.BaseUrl = Next(); break;
                case "--login-path": p.LoginPath = Next(); break;
                case "--timeout": p.TimeoutSeconds = int.TryParse(Next(), out var t) ? t : 30; break;
                case "--office": p.Office = Next(); break;
                case "--date": p.Date = Next(); break;
                case "--procedure": p.Procedure = Next(); break;
                case "--notes": p.Notes = Next(); break;
                case "--email": p.Email = Next(); break;
                case "--phone": p.Phone = Next(); break;
                case "--address": p.Address = Next(); break;
                case "--postal-code": p.PostalCode = Next(); break;
                case "--municipality": p.Municipality = Next(); break;
                case "--document-id": p.DocumentId = Next(); break;
                case "--output" or "-o": p.Output = Next(); break;
                default:
                    if (a.StartsWith("-")) { /* ignore unknown for forward compat */ }
                    else positionals.Add(a);
                    break;
            }
        }
        if (positionals.Count > 0) p.Command = positionals[0].ToLowerInvariant();
        return p;
    }

    private static AuthMethod ParseMethod(string? value) => (value ?? "").ToLowerInvariant() switch
    {
        "cert" or "certificado" or "certificate" or "certificado-digital" => AuthMethod.CertificadoDigital,
        "dnie" or "dni" or "dni-e" or "dnielectronico" => AuthMethod.DniElectronico,
        "clave" or "clave-pin" or "cl@ve" or "pin" => AuthMethod.ClavePin,
        "user" or "password" or "usuario" or "usuario-password" => AuthMethod.UsuarioPassword,
        _ => AuthMethod.UsuarioPassword
    };

    public const string HelpText = @"
ofviremp - Cliente de la Oficina Virtual de Empleo (Comunidad de Madrid)

USO:
  ofviremp <comando> [opciones]

COMANDOS:
  login                 Inicia sesión y verifica credenciales
  status                Consulta el estado de la demanda de empleo
  renew                 Renueva la demanda de empleo (DARDE)
  appointments          Lista citas
  request-appointment   Solicita una cita (--office, --date, --procedure)
  update-data           Actualiza datos personales (--email, --phone, --address, --postal-code, --municipality)
  list-docs             Lista documentos disponibles
  download-doc          Descarga un documento (--document-id, --output)
  list-certs            Lista certificados personales disponibles en el almacén del sistema
  logout                Cierra sesión

AUTENTICACIÓN (elige una):
  --method certificado   --cert /ruta/cert.pfx --cert-password <clave>
  --method dnie          --cert /ruta/dnie.pfx --cert-password <pin>   (o --dnie-pkcs11 /ruta/libpkcs11.so --dnie-pin <pin>)
  --method clave-pin     --clave-pin <codigo> [--clave-fixed <pin-fijo>]
  --method usuario       --username <usuario> --password <contraseña>

OPCIONES GENERALES:
  --base-url <url>      URL base del portal (configurable)
  --login-path <ruta>   Ruta de login (configurable)
  --dry-run             Simula las operaciones sin llamar al portal real (para pruebas)
  --json                Salida en JSON
  --verbose, -v         Salida detallada
  --timeout <seg>       Timeout en segundos (por defecto 30)
  --help, -h            Muestra esta ayuda
  --version             Muestra versión

EJEMPLOS:
  ofviremp status --method usuario --username 12345678A --password miClave --dry-run
  ofviremp renew --method certificado --cert ~/certs/fnmt.pfx --cert-password 1234
  ofviremp status --method dnie --dnie-pkcs11 /usr/lib/opensc-pkcs11.so --dnie-pin 123456
  ofviremp status --method clave-pin --clave-pin 123456
  ofviremp list-certs

NOTA:
  Los endpoints reales pueden configurarse con --base-url y --login-path.
  Use --dry-run para validar el flujo sin tocar el portal real.
  Certificados admitidos: Camerfirma, FNMT, DNIe (cualquier PFX/P12 válido).
";
}
