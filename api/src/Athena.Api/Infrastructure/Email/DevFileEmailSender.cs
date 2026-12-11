using System.Text;
using System.Text.RegularExpressions;
using Athena.Api.Common.Configuration;
using Athena.Api.Common.Email;
using Microsoft.Extensions.Options;

namespace Athena.Api.Infrastructure.Email;

/// <summary>
/// Development sending: writes every mail as a text file into a folder and into the log,
/// so that confirmation links are visible without a mail server. Does not replace real sending
/// (SMTP/Anbieter folgt vor dem ersten Deployment).
/// </summary>
public sealed partial class DevFileEmailSender(
    IHostEnvironment environment,
    IOptions<AthenaOptions> options,
    TimeProvider timeProvider,
    ILogger<DevFileEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var mail = options.Value.Mail;
        var directory = Path.Combine(environment.ContentRootPath, mail.DevPickupDirectory);
        Directory.CreateDirectory(directory);

        var stamp = timeProvider.GetUtcNow().ToString("yyyyMMdd-HHmmss-fff");
        var recipient = UnsafeFileChars().Replace(message.To.ToLowerInvariant(), "_");
        var path = Path.Combine(directory, $"{stamp}-{recipient}.txt");

        var content = new StringBuilder()
            .AppendLine($"Von: {mail.From}")
            .AppendLine($"An: {message.To}")
            .AppendLine($"Betreff: {message.Subject}")
            .AppendLine()
            .AppendLine(message.TextBody)
            .ToString();

        await File.WriteAllTextAsync(path, content, Encoding.UTF8, cancellationToken);

        logger.LogInformation("Development mail to {To}: {Subject} (file: {Path})", message.To, message.Subject, path);
    }

    [GeneratedRegex("[^a-z0-9@._-]")]
    private static partial Regex UnsafeFileChars();
}
