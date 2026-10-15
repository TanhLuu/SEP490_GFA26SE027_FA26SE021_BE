using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BizConnect.IAM.Infrastructure.Notification;

public sealed class NotificationEmailOptions
{
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "";
    public string KeyId { get; set; } = "";
    public string Credential { get; set; } = "";
    public string WebBaseUrl { get; set; } = "";
    public bool AllowDevelopmentHttp { get; set; }
    // This property is a credential container. Never log options or bind them to an API response.
    public override string ToString() => "[REDACTED]";
    public bool IsValid(bool development)
        => !Enabled || IsEndpoint(BaseUrl, development, false) && IsEndpoint(WebBaseUrl, development, true)
            && KeyId is not null && Credential is not null && Regex.IsMatch(KeyId, "^[A-Za-z0-9_-]{1,50}$") && Credential.Length is >= 32 and <= 512
            && !Credential.Any(char.IsWhiteSpace);
    private bool IsEndpoint(string value, bool development, bool browser)
        => Uri.TryCreate(value, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
            && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)
            && uri.AbsolutePath == "/"
            && (uri.Scheme == Uri.UriSchemeHttps || development && AllowDevelopmentHttp && uri.Scheme == Uri.UriSchemeHttp && (!browser || uri.IsLoopback));
}

/// <summary>Only transient post-commit content leaves IAM; no token HTML, DB access, durable secret queue or automatic resend.</summary>
public sealed class NotificationEmailSender(HttpClient http, IOptions<NotificationEmailOptions> options,
    IHostEnvironment environment, ILogger<NotificationEmailSender> logger)
    : IAccountActionMessageSender, IStaffWelcomeMessageSender
{
    public Task SendAsync(Guid accountId, string email, string displayName, AccountActionTokenPurpose purpose,
        string rawToken, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        var code = purpose switch
        {
            AccountActionTokenPurpose.EMAIL_VERIFICATION => "EMAIL_VERIFICATION",
            AccountActionTokenPurpose.PASSWORD_RESET => "PASSWORD_RESET",
            _ => throw new InvalidOperationException("Unsupported IAM email purpose.")
        };
        var path = purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION ? "verify-email" : "reset-password";
        // Stable for transport replays of this token, different for an IAM-authorized user resend.
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(code + ":" + rawToken));
        var id = new Guid(bytes.AsSpan(0, 16));
        CryptographicOperations.ZeroMemory(bytes);
        return SendCoreAsync(id, accountId, email, displayName, code, path, rawToken, expiresAt,
            [new("displayName", displayName)], cancellationToken);
    }

    private Task SendCoreAsync(Guid id, Guid? accountId, string email, string? displayName, string code,
        string path, string token, DateTimeOffset expiresAt, Variable[] variables, CancellationToken ct)
    {
        var config = options.Value;
        if (!config.Enabled || !config.IsValid(environment.IsDevelopment())) return Task.CompletedTask;
        var action = new Uri(new Uri(config.WebBaseUrl), path).AbsoluteUri + "?token=" + Uri.EscapeDataString(token);
        var values = variables.Concat(new[] { new Variable("actionUrl", action),
            new Variable("expiresAt", expiresAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)) }).ToArray();

        return SendDeliveryAsync(id, accountId, email, displayName, code, values, ct);
    }

    public Task<bool> SendAdministratorWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName,
        string password, CancellationToken ct)
    {
        var config = options.Value;
        if (!config.Enabled || !config.IsValid(environment.IsDevelopment())) return Task.FromResult(false);
        var login = new Uri(new Uri(config.WebBaseUrl), "login").AbsoluteUri;
        return SendDeliveryAsync(requestId, accountId, email, displayName, "ASSOCIATION_ADMIN_WELCOME",
            [new("displayName", displayName), new("temporaryPassword", password), new("actionUrl", login)], ct);
    }

    public Task<bool> SendStaffWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string roleName,
        string creatorDisplayName, string temporaryPassword, CancellationToken ct)
    {
        var config = options.Value;
        if (!config.Enabled || !config.IsValid(environment.IsDevelopment())) return Task.FromResult(false);
        var login = new Uri(new Uri(config.WebBaseUrl), "login").AbsoluteUri;
        return SendDeliveryAsync(requestId, accountId, email, displayName, "ASSOCIATION_STAFF_WELCOME",
            [new("displayName", displayName), new("temporaryPassword", temporaryPassword), new("actionUrl", login),
             new("roleName", roleName), new("inviterDisplayName", creatorDisplayName)], ct);
    }

    private async Task<bool> SendDeliveryAsync(Guid id, Guid? accountId, string email, string? displayName, string code,
        Variable[] values, CancellationToken ct)
    {
        var config = options.Value;
        if (!config.Enabled || !config.IsValid(environment.IsDevelopment())) return false;
        var correlation = Guid.NewGuid().ToString("D");
        try
        {
            using var channel = Grpc.Net.Client.GrpcChannel.ForAddress(config.BaseUrl, new Grpc.Net.Client.GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false });
            var grpcClient = new BizConnect.Contracts.Notification.V1.NotificationEmailService.NotificationEmailServiceClient(channel);
            var metadata = new Grpc.Core.Metadata
            {
                { "x-iam-delivery-keyid", config.KeyId },
                { "x-iam-delivery-credential", config.Credential },
                { "x-correlation-id", correlation }
            };

            var grpcReq = new BizConnect.Contracts.Notification.V1.DeliverEmailRequest
            {
                RequestId = id.ToString("D"),
                TemplateCode = code,
                RecipientAccountId = accountId?.ToString("D") ?? string.Empty,
                RecipientEmail = email,
                RecipientDisplayName = displayName ?? string.Empty,
                CorrelationId = correlation
            };
            foreach (var v in values)
            {
                grpcReq.TemplateVariables.Add(new BizConnect.Contracts.Notification.V1.EmailVariableItem { Name = v.Name, Value = v.Value });
            }

            var grpcResult = await grpcClient.DeliverEmailAsync(grpcReq, metadata, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            var outcome = grpcResult.Accepted && grpcResult.Status == "SENT" && grpcResult.RequestId == id.ToString("D") && Guid.TryParse(grpcResult.DeliveryAttemptId, out var attempt) && attempt != Guid.Empty
                ? "SMTP_ACCEPTED"
                : "FAILED";
            logger.LogInformation("IAM email delivery result. RequestId={RequestId}, Outcome={Outcome}, CorrelationId={CorrelationId}",
                id, outcome, correlation);
            return outcome == "SMTP_ACCEPTED";
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode is not (Grpc.Core.StatusCode.Unavailable or Grpc.Core.StatusCode.DeadlineExceeded or Grpc.Core.StatusCode.Unimplemented))
        {
            logger.LogWarning("IAM email delivery declined. RequestId={RequestId}, HttpStatus={HttpStatus}", id, (int)ex.StatusCode);
            return false;
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode is Grpc.Core.StatusCode.Unavailable or Grpc.Core.StatusCode.DeadlineExceeded or Grpc.Core.StatusCode.Unimplemented)
        {
            // Same request identity and credentials in the transport fallback.
        }
        catch (Exception)
        {
            logger.LogWarning("IAM email delivery unconfirmed. RequestId={RequestId}", id);
            return false;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(config.BaseUrl), "api/internal/email-deliveries"));
        request.Headers.Add("X-IAM-Delivery-KeyId", config.KeyId);
        request.Headers.Add("X-IAM-Delivery-Credential", config.Credential);
        request.Headers.Add("X-Correlation-ID", correlation);
        request.Content = JsonContent.Create(new DeliveryRequest(id, code, accountId, email, displayName, values, correlation));
        try
        {
            // Exactly one bounded HTTP attempt. Default HttpClient loggers are removed in DI.
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("IAM email delivery declined. RequestId={RequestId}, HttpStatus={HttpStatus}", id, (int)response.StatusCode);
                return false;
            }
            var result = await response.Content.ReadFromJsonAsync<DeliveryResult>(cancellationToken: ct);
            var outcome = result?.RequestId == id && result.DeliveryAttemptId is not null
                ? result.Status switch { "SENT" => "SMTP_ACCEPTED", "FAILED" => "FAILED", "PENDING" => "IN_PROGRESS", _ => "INVALID_RESPONSE" }
                : "INVALID_RESPONSE";
            logger.LogInformation("IAM email delivery result. RequestId={RequestId}, Outcome={Outcome}, CorrelationId={CorrelationId}",
                id, outcome, correlation);
            return outcome == "SMTP_ACCEPTED";
        }
        catch (Exception)
        {
            // Includes cancelled/timeout/invalid responses. Never log the exception or any response/body/header.
            logger.LogWarning("IAM email delivery unconfirmed. RequestId={RequestId}, Outcome={Outcome}", id, "UNCONFIRMED");
            return false;
        }
    }
    private sealed record Variable(string Name, string Value)
    {
        public override string ToString() => "[REDACTED]";
    }
    private sealed record DeliveryRequest(Guid RequestId, string TemplateCode, Guid? RecipientAccountId,
        string RecipientEmail, string? RecipientDisplayName, Variable[] TemplateVariables, string CorrelationId)
    {
        public override string ToString() => "[REDACTED]";
    }
    private sealed record DeliveryResult(Guid RequestId, Guid? DeliveryAttemptId, string? Status, string? Code);
}
