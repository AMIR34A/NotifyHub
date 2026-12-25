namespace NotifyHub.Shared.Utility.AppSettings.Sms;

public sealed class FarazSmsOptions : BaseSmsOptions
{
    public required string LineNumber { get; set; }

    public string NumberFormat { get; set; } = "english";

    public string BaseUrl { get; set; } = "https://api.farazsms.com";

    public string? PatternCode { get; set; }
}
