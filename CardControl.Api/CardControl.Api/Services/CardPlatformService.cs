
using System.Net;
using System.Text.Json;

namespace CardControl.Api.Services;

public class CardPlatformService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public CardPlatformService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    // Step 1: Exchange PAN for card token
    public async Task<string> TokenisePanAsync(
        string pan,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = _configuration["DownstreamServices:TokenisationUrl"];

        var client = _httpClientFactory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"{baseUrl}/tokens",
            new { pan },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw await CreateDownstreamException(response);

        var result = await response.Content.ReadFromJsonAsync<TokenisationResponse>(
            cancellationToken: cancellationToken);

        return result?.CardToken
            ?? throw new InvalidOperationException(
                "Tokenisation service returned an invalid response.");
    }

    // Step 2: Retrieve card details
    public async Task<CardDetails> GetCardAsync(
        string cardToken,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = _configuration["DownstreamServices:CardPlatformUrl"];

        var client = _httpClientFactory.CreateClient();

        using var response = await client.GetAsync(
            $"{baseUrl}/cards/{Uri.EscapeDataString(cardToken)}",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw await CreateDownstreamException(response);

        var card = await response.Content.ReadFromJsonAsync<CardDetails>(
            cancellationToken: cancellationToken);

        return card ?? throw new InvalidOperationException(
            "Card platform returned an invalid response.");
    }

    // Step 3: Lock or unlock card
    public async Task ChangeCardStatusAsync(
        string cardToken,
        string action,
        string initiatingUser,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = _configuration["DownstreamServices:CardPlatformUrl"];

        var client = _httpClientFactory.CreateClient();

        var requestBody = new
        {
            initiatingUser,
            channel = "partner-app"
        };

        using var response = await client.PostAsJsonAsync(
            $"{baseUrl}/cards/{Uri.EscapeDataString(cardToken)}/{action}",
            requestBody,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw await CreateDownstreamException(response);
    }

    private static async Task<DownstreamApiException>
        CreateDownstreamException(HttpResponseMessage response)
    {
        string? code = null;

        try
        {
            var body = await response.Content.ReadAsStringAsync();

            using var document = JsonDocument.Parse(body);

            if (document.RootElement.TryGetProperty(
                "code", out var codeElement))
            {
                code = codeElement.GetString();
            }
        }
        catch (JsonException)
        {
            // Do not expose raw downstream response content.
        }

        return new DownstreamApiException(response.StatusCode, code);
    }
}

public class TokenisationResponse
{
    public string CardToken { get; set; } = string.Empty;
}

public class CardDetails
{
    public string CardToken { get; set; } = string.Empty;
    public string? CorporateId { get; set; }
    public string? CardholderName { get; set; }
    public string? MaskedPan { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class DownstreamApiException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public string? ErrorCode { get; }

    public DownstreamApiException(
        HttpStatusCode statusCode,
        string? errorCode)
        : base("A downstream service returned an error.")
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }
}

