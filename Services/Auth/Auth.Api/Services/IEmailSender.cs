namespace Auth.Api.Services;

public interface IEmailSender
{
    Task SendEmailAsync(string toEmail, string subject, string body);
}

public class MockEmailSender : IEmailSender
{
    private readonly ILogger<MockEmailSender> _logger;

    public MockEmailSender(ILogger<MockEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendEmailAsync(string toEmail, string subject, string body)
    {
        _logger.LogInformation("[MockEmailSender] Sending email to {ToEmail}. Subject: {Subject}. Body: {Body}", toEmail, subject, body);
        return Task.CompletedTask;
    }
}

