namespace ChokusAlert;

public class ChokusAlertOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Pass { get; set; }
    public string? FromEmail { get; set; }
    public string[]? AlertRecipients { get; set; }

    // Optional: Allow users to define how long to mute duplicate errors
    public int MuteDuplicateErrorsMinutes { get; set; } = 5;
}