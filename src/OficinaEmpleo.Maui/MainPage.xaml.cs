using OficinaEmpleo.Core;

namespace OficinaEmpleo.Maui;

public partial class MainPage : ContentPage
{
    private OficinaEmpleoClient? _client;
    private readonly OficinaEmpleoOptions _baseOptions;

    public MainPage()
    {
        InitializeComponent();
        _baseOptions = new OficinaEmpleoOptions();
        MethodPicker.SelectedIndex = 0;
        AppointmentDatePicker.Date = DateTime.Today.AddDays(1);
    }

    private OficinaEmpleoClient GetClient()
    {
        var opts = new OficinaEmpleoOptions
        {
            BaseUrl = _baseOptions.BaseUrl,
            LoginPath = _baseOptions.LoginPath,
            RenewDemandPath = _baseOptions.RenewDemandPath,
            DemandStatusPath = _baseOptions.DemandStatusPath,
            AppointmentsPath = _baseOptions.AppointmentsPath,
            PersonalDataPath = _baseOptions.PersonalDataPath,
            DocumentsPath = _baseOptions.DocumentsPath,
            DryRun = DryRunCheck.IsChecked
        };
        // Recreate client when mode changes to keep behavior predictable.
        if (_client == null || _client.IsLoggedIn == false)
        {
            _client?.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _client = new OficinaEmpleoClient(opts);
        }
        else
        {
            // if already logged in, keep it
        }
        return _client;
    }

    private AuthConfig BuildAuthConfig()
    {
        var method = MethodPicker.SelectedIndex switch
        {
            1 => AuthMethod.CertificadoDigital,
            2 => AuthMethod.DniElectronico,
            3 => AuthMethod.ClavePin,
            _ => AuthMethod.UsuarioPassword
        };

        return new AuthConfig
        {
            Method = method,
            Username = NullIfEmpty(UsernameEntry.Text),
            Password = NullIfEmpty(PasswordEntry.Text),
            CertificatePath = NullIfEmpty(CertPathEntry.Text),
            CertificatePassword = NullIfEmpty(CertPasswordEntry.Text),
            DniePkcs11LibraryPath = NullIfEmpty(DniePkcs11Entry.Text),
            DniePin = NullIfEmpty(CertPasswordEntry.Text), // reuse for simplicity
            ClavePinCode = NullIfEmpty(ClavePinEntry.Text)
        };
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        try
        {
            // Force new client on login to reflect DryRun toggle / new auth
            if (_client != null) await _client.DisposeAsync();
            _client = new OficinaEmpleoClient(new OficinaEmpleoOptions { DryRun = DryRunCheck.IsChecked, BaseUrl = _baseOptions.BaseUrl });
            var result = await _client.LoginAsync(BuildAuthConfig());
            ShowResult(result);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void OnStatusClicked(object sender, EventArgs e) => await RunAsync(c => c.GetDemandStatusAsync());
    private async void OnRenewClicked(object sender, EventArgs e) => await RunAsync(c => c.RenewDemandAsync());
    private async void OnAppointmentsClicked(object sender, EventArgs e) => await RunAsync(c => c.GetAppointmentsAsync());
    private async void OnDocumentsClicked(object sender, EventArgs e) => await RunAsync(c => c.ListDocumentsAsync());

    private async void OnRequestAppointmentClicked(object sender, EventArgs e)
    {
        await RunAsync(c => c.RequestAppointmentAsync(new AppointmentRequest
        {
            Office = OfficeEntry.Text?.Trim() ?? "",
            PreferredDate = DateOnly.FromDateTime(AppointmentDatePicker.Date),
            Procedure = string.IsNullOrWhiteSpace(ProcedureEntry.Text) ? "Atención demanda" : ProcedureEntry.Text.Trim()
        }));
    }

    private async void OnUpdateDataClicked(object sender, EventArgs e)
    {
        await RunAsync(c => c.UpdatePersonalDataAsync(new PersonalDataUpdate
        {
            Email = NullIfEmpty(EmailEntry.Text),
            Phone = NullIfEmpty(PhoneEntry.Text),
            Address = NullIfEmpty(AddressEntry.Text),
            PostalCode = NullIfEmpty(PostalCodeEntry.Text),
            Municipality = NullIfEmpty(MunicipalityEntry.Text)
        }));
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        await RunAsync(c => c.LogoutAsync());
    }

    private async Task RunAsync(Func<OficinaEmpleoClient, Task<OperationResult>> action)
    {
        try
        {
            if (_client == null)
            {
                ShowResult(OperationResult.Fail("Primero inicie sesión."));
                return;
            }
            var result = await action(_client);
            ShowResult(result);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ShowResult(OperationResult result)
    {
        var lines = new List<string>
        {
            result.Success ? "✅ " + result.Message : "❌ " + result.Message
        };
        if (!string.IsNullOrWhiteSpace(result.Details)) lines.Add("Detalle: " + result.Details);
        foreach (var kv in result.Data) lines.Add($"- {kv.Key}: {kv.Value}");
        lines.Add($"({result.Timestamp:yyyy-MM-dd HH:mm:ss} UTC)");
        ResultLabel.Text = string.Join(Environment.NewLine, lines);
    }

    private void ShowError(Exception ex)
    {
        ResultLabel.Text = "❌ Error: " + ex.Message;
    }
}
