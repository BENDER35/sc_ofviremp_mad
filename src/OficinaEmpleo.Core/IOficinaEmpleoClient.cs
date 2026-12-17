namespace OficinaEmpleo.Core;

public interface IOficinaEmpleoClient : IAsyncDisposable
{
    Task<OperationResult> LoginAsync(AuthConfig auth, CancellationToken ct = default);
    Task<OperationResult> RenewDemandAsync(CancellationToken ct = default);
    Task<OperationResult> GetDemandStatusAsync(CancellationToken ct = default);
    Task<OperationResult> GetAppointmentsAsync(CancellationToken ct = default);
    Task<OperationResult> RequestAppointmentAsync(AppointmentRequest request, CancellationToken ct = default);
    Task<OperationResult> UpdatePersonalDataAsync(PersonalDataUpdate update, CancellationToken ct = default);
    Task<OperationResult> ListDocumentsAsync(CancellationToken ct = default);
    Task<OperationResult> DownloadDocumentAsync(string documentId, string destinationPath, CancellationToken ct = default);
    Task<OperationResult> LogoutAsync(CancellationToken ct = default);
}
