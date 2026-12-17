using System.Net;
using System.Net.Mail;
using Leds.Player.Application.Abstractions;
using Leds.Player.Domain.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Leds.Player.Infrastructure.Security;

public sealed class SmtpAccountEmailSender : IAccountEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpAccountEmailSender> _logger;

    public SmtpAccountEmailSender(
        IConfiguration configuration,
        ILogger<SmtpAccountEmailSender> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public Task SendVerificationEmailAsync(
        EmailAddress recipient,
        string rawToken,
        CancellationToken cancellationToken) =>
        SendAsync(
            recipient,
            $"Confirmez votre adresse — {PlayerBranding.GameTitle}",
            "verify-email",
            rawToken,
            cancellationToken);

    public Task SendPasswordResetEmailAsync(
        EmailAddress recipient,
        string rawToken,
        CancellationToken cancellationToken) =>
        SendAsync(
            recipient,
            $"Réinitialisez votre mot de passe — {PlayerBranding.GameTitle}",
            "password-reset",
            rawToken,
            cancellationToken);

    private async Task SendAsync(
        EmailAddress recipient,
        string subject,
        string route,
        string rawToken,
        CancellationToken cancellationToken)
    {
        var defaultClientBaseUrl = new UriBuilder(Uri.UriSchemeHttp, "localhost", 5173).Uri.AbsoluteUri;
        var baseUrl = (_configuration["Authentication:Email:PublicClientBaseUrl"] ?? defaultClientBaseUrl)
            .TrimEnd('/');
        var actionUrl = $"{baseUrl}/{route}?token={Uri.EscapeDataString(rawToken)}";
        var mode = _configuration["Authentication:Email:Mode"] ?? "Smtp";

        if (string.Equals(mode, "Log", StringComparison.OrdinalIgnoreCase))
        {
            // Authentication links and recipient addresses are private data. Development
            // mode deliberately logs neither the address nor the bearer credential.
            _logger.LogInformation(
                "Development account email suppressed. Configure SMTP to receive one-time account links.");
            return;
        }

        var host = _configuration["Authentication:Email:Smtp:Host"];
        var from = _configuration["Authentication:Email:From"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
            throw new InvalidOperationException("SMTP host and Authentication:Email:From must be configured.");

        var port = _configuration.GetValue("Authentication:Email:Smtp:Port", 587);
        var username = _configuration["Authentication:Email:Smtp:Username"];
        var password = _configuration["Authentication:Email:Smtp:Password"];

        using var message = new MailMessage(from, recipient.Value)
        {
            Subject = subject,
            Body = $"Ouvrez ce lien à usage unique : {actionUrl}\n\nSi vous n'êtes pas à l'origine de cette demande, ignorez ce message.",
            IsBodyHtml = false
        };
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = string.IsNullOrWhiteSpace(username)
        };
        if (!string.IsNullOrWhiteSpace(username))
            client.Credentials = new NetworkCredential(username, password);

        cancellationToken.ThrowIfCancellationRequested();
        await client.SendMailAsync(message, cancellationToken);
    }
}
