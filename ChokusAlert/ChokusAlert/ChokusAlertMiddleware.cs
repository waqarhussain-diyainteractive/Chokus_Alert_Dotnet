using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;
using System.Text;

namespace ChokusAlert;

public class ChokusAlertMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ChokusAlertOptions _options;
    private readonly IMemoryCache _cache;

    public ChokusAlertMiddleware(RequestDelegate next, IOptions<ChokusAlertOptions> options, IMemoryCache cache)
    {
        _next = next;
        _options = options.Value;
        _cache = cache;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            // FAST RESPONSE & RELIABILITY: 
            // Extract HTTP data now. HttpContext dies after the request ends, 
            // so we cannot pass it into a background thread.
            string path = context.Request.Path.Value ?? "Unknown Path";
            string method = context.Request.Method;
            string userAgent = context.Request.Headers.UserAgent.ToString();

            // Offload email sending to a background thread so the user doesn't wait
            _ = Task.Run(() => SafeSendEmailAlertAsync(ex, path, method, userAgent));

            // Rethrow immediately so ASP.NET handles the error normally
            throw;
        }
    }

    private async Task SafeSendEmailAlertAsync(Exception ex, string path, string method, string userAgent)
    {
        if (string.IsNullOrEmpty(_options.Host) || string.IsNullOrEmpty(_options.User) ||
            string.IsNullOrEmpty(_options.Pass) || _options.AlertRecipients == null ||
            !_options.AlertRecipients.Any())
        {
            return;
        }

        string errorHash = GenerateErrorHash(ex);

        // ANTI-SPAM: Mute duplicate errors for the configured time
        if (_cache.TryGetValue(errorHash, out _)) return;
        _cache.Set(errorHash, true, TimeSpan.FromMinutes(_options.MuteDuplicateErrorsMinutes));

        try
        {
            string location = "Unknown Location";
            if (!string.IsNullOrWhiteSpace(ex.StackTrace))
            {
                var stackLines = ex.StackTrace.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                var firstAppLine = stackLines.FirstOrDefault(l => l.Contains(" at ") && !l.Contains("Microsoft.") && !l.Contains("System."));
                location = firstAppLine?.Trim() ?? stackLines.FirstOrDefault()?.Trim() ?? location;
            }

            string timeNow = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss UTC");
            string shortErrorMsg = ex.Message.Length > 60 ? ex.Message.Substring(0, 57) + "..." : ex.Message;

            // PROFESSIONAL CONTEXT: Clean HTML Email
            var htmlBody = $@"
            <div style='font-family: Arial, sans-serif; color: #333; max-width: 800px; margin: 0 auto; border: 1px solid #e0e0e0; border-radius: 8px; overflow: hidden;'>
                <div style='background-color: #d9534f; color: white; padding: 15px 20px;'>
                    <h2 style='margin: 0; font-size: 18px;'>Chokus Alert: Exception Detected</h2>
                </div>
                <div style='padding: 20px;'>
                    <table style='width: 100%; border-collapse: collapse;'>
                        <tr><td style='padding: 8px 0; border-bottom: 1px solid #eee;'><strong>Type:</strong></td><td style='padding: 8px 0; border-bottom: 1px solid #eee; color: #d9534f;'>{ex.GetType().Name}</td></tr>
                        <tr><td style='padding: 8px 0; border-bottom: 1px solid #eee;'><strong>Message:</strong></td><td style='padding: 8px 0; border-bottom: 1px solid #eee;'>{ex.Message}</td></tr>
                        <tr><td style='padding: 8px 0; border-bottom: 1px solid #eee;'><strong>Location:</strong></td><td style='padding: 8px 0; border-bottom: 1px solid #eee;'><code>{location}</code></td></tr>
                        <tr><td style='padding: 8px 0; border-bottom: 1px solid #eee;'><strong>Request:</strong></td><td style='padding: 8px 0; border-bottom: 1px solid #eee;'>{method} {path}</td></tr>
                        <tr><td style='padding: 8px 0; border-bottom: 1px solid #eee;'><strong>Time:</strong></td><td style='padding: 8px 0; border-bottom: 1px solid #eee;'>{timeNow}</td></tr>
                        <tr><td style='padding: 8px 0; border-bottom: 1px solid #eee;'><strong>Client:</strong></td><td style='padding: 8px 0; border-bottom: 1px solid #eee; font-size: 12px; color: #666;'>{userAgent}</td></tr>
                    </table>
                    <h3 style='margin-top: 20px; font-size: 14px; color: #555;'>Stack Trace</h3>
                    <div style='background-color: #f8f9fa; padding: 15px; border-radius: 5px; font-family: monospace; font-size: 12px; white-space: pre-wrap; overflow-x: auto; color: #555;'>
                        {ex.StackTrace}
                    </div>
                </div>
                <div style='background-color: #f1f1f1; color: #888; text-align: center; padding: 10px; font-size: 12px;'>
                    Generated automatically by Chokus Alert System.
                </div>
            </div>";

            using var message = new MailMessage();
            message.From = new MailAddress(_options.FromEmail ?? _options.User);

            foreach (var email in _options.AlertRecipients.Where(e => !string.IsNullOrWhiteSpace(e)))
            {
                message.To.Add(email.Trim());
            }

            message.Subject = $"[Chokus] {ex.GetType().Name}: {shortErrorMsg}";
            message.Body = htmlBody;
            message.IsBodyHtml = true; // Required for professional HTML formatting

            using var client = new SmtpClient(_options.Host, _options.Port)
            {
                Credentials = new NetworkCredential(_options.User, _options.Pass),
                EnableSsl = true
            };

            await client.SendMailAsync(message);
        }
        catch
        {
            // FULL SECURITY: If the email fails, the app survives.
        }
    }

    private string GenerateErrorHash(Exception ex)
    {
        using var md5 = MD5.Create();
        var inputBytes = Encoding.UTF8.GetBytes(ex.Message + ex.StackTrace);
        return Convert.ToHexString(md5.ComputeHash(inputBytes));
    }
}