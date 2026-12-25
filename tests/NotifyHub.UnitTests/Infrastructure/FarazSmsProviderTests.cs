using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NotifyHub.Infrastructure.Services.SMSs;
using NotifyHub.Shared.Utility.AppSettings;
using NotifyHub.Shared.Utility.AppSettings.Email;
using NotifyHub.Shared.Utility.AppSettings.Sms;

namespace NotifyHub.UnitTests.Infrastructure;

public class FarazSmsProviderTests
{
    private const string ApiKey = "test-faraz-api-key";
    private const string LineNumber = "90008361";
    private const string Receiver = "09120000000";
    private const string Message = "Hello from NotifyHub";
    private const string PatternCode = "otp-pattern-code";

    [Fact]
    public async Task SendAsync_PostsSimpleSms_WithApiKeyHeaderAndExpectedJsonPayload()
    {
        var handler = new RecordingHttpMessageHandler(SuccessResponse());
        var sut = CreateProvider(handler);

        var result = await sut.SendAsync(Receiver, Message, CancellationToken.None);

        result.Succeed.Should().BeTrue();
        handler.Method.Should().Be(HttpMethod.Post);
        handler.RequestUri.Should().Be(new Uri("https://api.farazsms.com/ws/v1/sms/simple"));
        handler.ApiKeyHeader.Should().Be(ApiKey);
        handler.AcceptMediaTypes.Should().Contain("application/json");
        handler.ContentType.Should().Be("application/json");

        using var payload = JsonDocument.Parse(handler.LastBody!);
        payload.RootElement.GetProperty("text").GetString().Should().Be(Message);
        payload.RootElement.GetProperty("line_number").GetString().Should().Be(LineNumber);
        payload.RootElement.GetProperty("number_format").GetString().Should().Be("english");
        payload.RootElement.GetProperty("recipients").EnumerateArray()
            .Select(item => item.GetString())
            .Should().Equal(Receiver);
    }

    [Fact]
    public async Task SendPatternAsync_PostsPatternSms_WithApiKeyHeaderAndExpectedJsonPayload()
    {
        var handler = new RecordingHttpMessageHandler(SuccessResponse());
        var sut = CreateProvider(handler);
        var attributes = new Dictionary<string, string> { ["var1"] = "val1" };

        var result = await sut.SendPatternAsync(Receiver, attributes, CancellationToken.None, PatternCode);

        result.Succeed.Should().BeTrue();
        handler.Method.Should().Be(HttpMethod.Post);
        handler.RequestUri.Should().Be(new Uri("https://api.farazsms.com/ws/v1/sms/pattern"));
        handler.ApiKeyHeader.Should().Be(ApiKey);
        handler.AcceptMediaTypes.Should().Contain("application/json");
        handler.ContentType.Should().Be("application/json");

        using var payload = JsonDocument.Parse(handler.LastBody!);
        payload.RootElement.GetProperty("code").GetString().Should().Be(PatternCode);
        payload.RootElement.GetProperty("recipient").GetString().Should().Be(Receiver);
        payload.RootElement.GetProperty("line_number").GetString().Should().Be(LineNumber);
        payload.RootElement.GetProperty("number_format").GetString().Should().Be("english");
        payload.RootElement.GetProperty("attributes").GetProperty("var1").GetString().Should().Be("val1");
    }

    [Fact]
    public async Task GetBalanceAsync_GetsAccountBalance_WithApiKeyHeader()
    {
        var handler = new RecordingHttpMessageHandler(SuccessResponse());
        var sut = CreateProvider(handler);

        var result = await sut.GetBalanceAsync(CancellationToken.None);

        result.Succeed.Should().BeTrue();
        handler.Method.Should().Be(HttpMethod.Get);
        handler.RequestUri.Should().Be(new Uri("https://api.farazsms.com/ws/v1/account/balance"));
        handler.ApiKeyHeader.Should().Be(ApiKey);
    }

    private static FarazSmsProvider CreateProvider(HttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.farazsms.com/")
        };

        return new FarazSmsProvider(Options.Create(CreateAppSettings()), httpClient);
    }

    private static AppSettings CreateAppSettings() => new()
    {
        MessageBrokers = new MessageBrokers
        {
            RabbitMQ = new RabbitMqOptions
            {
                HostName = "localhost",
                Port = 5672,
                UserName = "guest",
                Password = "guest",
                VirtualHost = "/",
                ConsumerDispatchConcurrency = 1
            }
        },
        SmsProviders = new SmsProviders
        {
            Kavenegar = new KavenegarOptions { ApiKey = "kavenegar", Sender = "1000" },
            SmsIr = new SmsIrOptions { ApiKey = "smsir", LineNumber = 3000 },
            FarazSms = new FarazSmsOptions
            {
                ApiKey = ApiKey,
                LineNumber = LineNumber,
                NumberFormat = "english",
                BaseUrl = "https://api.farazsms.com",
                PatternCode = PatternCode
            }
        },
        EmailProviders = new EmailProviders
        {
            Base = new BaseEmailOptions { DefaultEmailAddress = "noreply@example.com" }
        }
    };

    private static HttpResponseMessage SuccessResponse() => new(HttpStatusCode.OK)
    {
        Content = new StringContent("""{"status":"success","message":"","data":{}}""", Encoding.UTF8, "application/json")
    };

    private sealed class RecordingHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;

        public RecordingHttpMessageHandler(HttpResponseMessage response) => _response = response;

        public HttpMethod? Method { get; private set; }

        public Uri? RequestUri { get; private set; }

        public string? ApiKeyHeader { get; private set; }

        public IReadOnlyList<string> AcceptMediaTypes { get; private set; } = [];

        public string? ContentType { get; private set; }

        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            ApiKeyHeader = request.Headers.TryGetValues("Api-Key", out var values)
                ? values.SingleOrDefault()
                : null;
            AcceptMediaTypes = request.Headers.Accept
                .Select(header => header.MediaType ?? string.Empty)
                .Where(mediaType => mediaType.Length > 0)
                .ToArray();
            ContentType = request.Content?.Headers.ContentType?.MediaType;

            if (request.Content is not null)
                LastBody = await request.Content.ReadAsStringAsync(cancellationToken);

            return _response;
        }
    }
}
