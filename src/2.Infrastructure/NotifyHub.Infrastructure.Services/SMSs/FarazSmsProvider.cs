using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using NotifyHub.Core.Contracts.Services;
using NotifyHub.Shared.Utility.AppSettings;
using NotifyHub.Shared.Utility.AppSettings.Sms;
using NotifyHub.Shared.Utility.Exceptions;
using NotifyHub.Shared.Utility.Results;

namespace NotifyHub.Infrastructure.Services.SMSs;

public class FarazSmsProvider : ISmsProvider
{
    public const string DefaultBaseUrl = "https://api.farazsms.com";
    public const string SimpleSmsPath = "ws/v1/sms/simple";
    public const string PatternSmsPath = "ws/v1/sms/pattern";
    public const string BalancePath = "ws/v1/account/balance";
    public const string ApiKeyHeaderName = "Api-Key";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly FarazSmsOptions _farazSmsOptions;
    private readonly HttpClient _httpClient;

    public FarazSmsProvider(IOptions<AppSettings> options)
        : this(options, CreateDefaultHttpClient(options.Value.SmsProviders.FarazSms))
    {
    }

    internal FarazSmsProvider(IOptions<AppSettings> options, HttpClient httpClient)
    {
        _farazSmsOptions = options.Value.SmsProviders.FarazSms;
        _httpClient = httpClient;

        if (_httpClient.BaseAddress is null)
        {
            var baseUrl = string.IsNullOrWhiteSpace(_farazSmsOptions.BaseUrl)
                ? DefaultBaseUrl
                : _farazSmsOptions.BaseUrl;
            _httpClient.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
        }
    }

    public async Task<IOperationResult> SendAsync(string receiver, string message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var payload = new FarazSimpleSmsRequest
        {
            Text = message,
            Recipients = [receiver],
            LineNumber = _farazSmsOptions.LineNumber,
            NumberFormat = ResolveNumberFormat()
        };

        return await PostAsync(SimpleSmsPath, payload, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IOperationResult> SendPatternAsync(
        string recipient,
        IReadOnlyDictionary<string, string> attributes,
        CancellationToken cancellationToken,
        string? patternCode = null)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var code = string.IsNullOrWhiteSpace(patternCode) ? _farazSmsOptions.PatternCode : patternCode;
        if (string.IsNullOrWhiteSpace(code))
            return OperationResult.Fail(ErrorType.Validation, ["Faraz SMS pattern code is required."]);

        var payload = new FarazPatternSmsRequest
        {
            Code = code,
            Attributes = attributes,
            Recipient = recipient,
            LineNumber = _farazSmsOptions.LineNumber,
            NumberFormat = ResolveNumberFormat()
        };

        return await PostAsync(PatternSmsPath, payload, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IOperationResult> GetBalanceAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var request = CreateRequest(HttpMethod.Get, BalancePath);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        return InterpretResponse(response, body);
    }

    public async Task Inquiry()
    {
        var result = await GetBalanceAsync(CancellationToken.None).ConfigureAwait(false);
        if (!result.Succeed)
            throw new InvalidOperationException($"Failed on {nameof(FarazSmsProvider)} balance inquiry.");
    }

    private async Task<IOperationResult> PostAsync<TPayload>(string path, TPayload payload, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, path);
        var json = JsonSerializer.Serialize(payload, SerializerOptions);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        return InterpretResponse(response, body);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, _farazSmsOptions.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    private IOperationResult InterpretResponse(HttpResponseMessage response, string body)
    {
        if (!response.IsSuccessStatusCode)
            return OperationResult.Fail(ErrorType.Unexpected, [$"Failed on {nameof(FarazSmsProvider)} Service"]);

        FarazApiResponse? apiResponse = null;
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                apiResponse = JsonSerializer.Deserialize<FarazApiResponse>(body, SerializerOptions);
            }
            catch (JsonException)
            {
                return OperationResult.Fail(ErrorType.Unexpected, [$"Failed on {nameof(FarazSmsProvider)} Service"]);
            }
        }

        if (apiResponse is not null &&
            string.Equals(apiResponse.Status, "success", StringComparison.OrdinalIgnoreCase))
            return OperationResult.Succuss();

        if (apiResponse is null && response.IsSuccessStatusCode)
            return OperationResult.Succuss();

        return OperationResult.Fail(ErrorType.Unexpected, [$"Failed on {nameof(FarazSmsProvider)} Service"]);
    }

    private string ResolveNumberFormat() =>
        string.IsNullOrWhiteSpace(_farazSmsOptions.NumberFormat) ? "english" : _farazSmsOptions.NumberFormat;

    private static HttpClient CreateDefaultHttpClient(FarazSmsOptions options)
    {
        var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl) ? DefaultBaseUrl : options.BaseUrl;
        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/")
        };
        httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return httpClient;
    }

    private sealed class FarazSimpleSmsRequest
    {
        [JsonPropertyName("text")]
        public required string Text { get; init; }

        [JsonPropertyName("recipients")]
        public required string[] Recipients { get; init; }

        [JsonPropertyName("line_number")]
        public required string LineNumber { get; init; }

        [JsonPropertyName("number_format")]
        public required string NumberFormat { get; init; }
    }

    private sealed class FarazPatternSmsRequest
    {
        [JsonPropertyName("code")]
        public required string Code { get; init; }

        [JsonPropertyName("attributes")]
        public required IReadOnlyDictionary<string, string> Attributes { get; init; }

        [JsonPropertyName("recipient")]
        public required string Recipient { get; init; }

        [JsonPropertyName("line_number")]
        public required string LineNumber { get; init; }

        [JsonPropertyName("number_format")]
        public required string NumberFormat { get; init; }
    }

    private sealed class FarazApiResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}
