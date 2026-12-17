using OficinaEmpleo.Cli;
using OficinaEmpleo.Core;
using Xunit;

namespace OficinaEmpleo.Tests;

public class ArgParserTests
{
    [Fact]
    public void Parse_Defaults_ToHelpCommand()
    {
        var p = ArgParser.Parse(Array.Empty<string>());
        Assert.Equal("help", p.Command);
    }

    [Fact]
    public void Parse_Status_WithUserPassword()
    {
        var p = ArgParser.Parse(new[] { "status", "--method", "usuario", "--username", "12345678A", "--password", "secret", "--dry-run" });
        Assert.Equal("status", p.Command);
        Assert.Equal(AuthMethod.UsuarioPassword, p.Method);
        Assert.Equal("12345678A", p.Username);
        Assert.Equal("secret", p.Password);
        Assert.True(p.DryRun);
    }

    [Fact]
    public void Parse_Certificate_Method()
    {
        var p = ArgParser.Parse(new[] { "renew", "--method", "certificado", "--cert", "/tmp/a.pfx", "--cert-password", "p" });
        Assert.Equal(AuthMethod.CertificadoDigital, p.Method);
        Assert.Equal("/tmp/a.pfx", p.CertificatePath);
        Assert.Equal("p", p.CertificatePassword);
    }

    [Fact]
    public void Parse_Dnie_Method_Aliases()
    {
        var p = ArgParser.Parse(new[] { "status", "-m", "dnie", "--dnie-pkcs11", "/usr/lib/opensc-pkcs11.so", "--dnie-pin", "123456" });
        Assert.Equal(AuthMethod.DniElectronico, p.Method);
        Assert.Equal("/usr/lib/opensc-pkcs11.so", p.DniePkcs11LibraryPath);
    }

    [Fact]
    public void Parse_ClavePin()
    {
        var p = ArgParser.Parse(new[] { "status", "--method", "clave-pin", "--clave-pin", "111222" });
        Assert.Equal(AuthMethod.ClavePin, p.Method);
        Assert.Equal("111222", p.ClavePinCode);
    }

    [Fact]
    public void Parse_RequestAppointment_Fields()
    {
        var p = ArgParser.Parse(new[] { "request-appointment", "--office", "Madrid Centro", "--date", "2026-12-20", "--procedure", "Renovación" });
        Assert.Equal("request-appointment", p.Command);
        Assert.Equal("Madrid Centro", p.Office);
        Assert.Equal("2026-12-20", p.Date);
        Assert.Equal("Renovación", p.Procedure);
    }
}
