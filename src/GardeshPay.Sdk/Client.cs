using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace GardeshPay.Sdk;

/// <summary>
/// Official GardeshPay Merchant API client (mirrors Node class <c>GardeshPay</c>).
/// </summary>
public sealed class GardeshPayClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly int _timeoutMs;

    public string ApiKey { get; }
    public string HmacSecret { get; }
    public string BaseUrl { get; }

    public GardeshPayClient(GardeshPayOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new ArgumentException("apiKey is required", nameof(options));
        if (string.IsNullOrWhiteSpace(options.HmacSecret))
            throw new ArgumentException("hmacSecret is required", nameof(options));
        if (string.IsNullOrWhiteSpace(options.BaseUrl))
            throw new ArgumentException("baseUrl is required (include /v1)", nameof(options));

        ApiKey = options.ApiKey.Trim();
        HmacSecret = options.HmacSecret.Trim();
        BaseUrl = options.BaseUrl.Trim().TrimEnd('/');
        _timeoutMs = options.TimeoutMs > 0 ? options.TimeoutMs : 30_000;

        if (options.HttpClient != null)
        {
            _http = options.HttpClient;
            _ownsHttp = false;
        }
        else
        {
            _http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(_timeoutMs) };
            _ownsHttp = true;
        }
    }

    /// <summary>Create a payment and get checkout / start-pay URLs.</summary>
    public Task<CreatePaymentResult> CreatePaymentAsync(
        CreatePaymentInput input,
        CancellationToken cancellationToken = default)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));

        var body = Compact(new Dictionary<string, object?>
        {
            ["orderRef"] = input.OrderRef,
            ["amountRial"] = input.AmountRial,
            ["returnUrl"] = input.ReturnUrl,
            ["callbackUrl"] = input.CallbackUrl,
            ["description"] = input.Description,
            ["expiresInSec"] = input.ExpiresInSec,
            ["gatewayId"] = input.GatewayId,
            ["customerMobile"] = input.CustomerMobile,
            ["customerFullName"] = input.CustomerFullName,
        });

        var idem = string.IsNullOrWhiteSpace(input.IdempotencyKey)
            ? Hmac.NewIdempotencyKey()
            : input.IdempotencyKey!;

        return RequestAsync<CreatePaymentResult>(
            HttpMethod.Post,
            "/payments",
            body,
            idem,
            input.CorrelationId,
            cancellationToken);
    }

    /// <summary>GET payment status (masked).</summary>
    public Task<PaymentResult> GetPaymentAsync(
        string paymentId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(paymentId))
            throw new ArgumentException("paymentId is required", nameof(paymentId));

        var path = "/payments/" + Uri.EscapeDataString(paymentId);
        return RequestAsync<PaymentResult>(
            HttpMethod.Get,
            path,
            body: null,
            idempotencyKey: null,
            correlationId: null,
            cancellationToken);
    }

    /// <summary>
    /// Authoritative verify before fulfillment (idempotent).
    /// Fulfill only when <c>status == "SUCCEEDED"</c>.
    /// </summary>
    public Task<VerifyPaymentResult> VerifyPaymentAsync(
        string paymentId,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(paymentId))
            throw new ArgumentException("paymentId is required", nameof(paymentId));

        var path = "/payments/" + Uri.EscapeDataString(paymentId) + "/verify";
        var idem = string.IsNullOrWhiteSpace(idempotencyKey)
            ? Hmac.NewIdempotencyKey()
            : idempotencyKey!;

        return RequestAsync<VerifyPaymentResult>(
            HttpMethod.Post,
            path,
            body: null,
            idempotencyKey: idem,
            correlationId: null,
            cancellationToken);
    }

    private async Task<T> RequestAsync<T>(
        HttpMethod method,
        string path,
        object? body,
        string? idempotencyKey,
        string? correlationId,
        CancellationToken cancellationToken)
    {
        var pathWithQuery = path.StartsWith("/") ? path : "/" + path;
        var url = BaseUrl + pathWithQuery;

        // Empty body for GET / body-less POST — matches Node; HMAC hashes empty string.
        string bodyText;
        if (method == HttpMethod.Get || body is null)
            bodyText = string.Empty;
        else
            bodyText = JsonSerializer.Serialize(body, JsonOptions);

        var timestamp = Hmac.UnixSeconds();
        var nonce = Hmac.NewNonce();
        // Sign against the public path as exposed under /v1 (matches Java filter).
        var signPath = "/v1" + pathWithQuery;
        var signature = Hmac.SignMerchantRequest(
            HmacSecret,
            method.Method,
            signPath,
            timestamp,
            nonce,
            bodyText);

        using var req = new HttpRequestMessage(method, url);
        req.Headers.TryAddWithoutValidation("Accept", "application/json");
        req.Headers.TryAddWithoutValidation("X-Api-Key", ApiKey);
        req.Headers.TryAddWithoutValidation("X-Timestamp", timestamp);
        req.Headers.TryAddWithoutValidation("X-Nonce", nonce);
        req.Headers.TryAddWithoutValidation("X-Signature", signature);
        if (!string.IsNullOrEmpty(idempotencyKey))
            req.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        if (!string.IsNullOrEmpty(correlationId))
            req.Headers.TryAddWithoutValidation("X-Correlation-Id", correlationId);

        if (!string.IsNullOrEmpty(bodyText))
            req.Content = new StringContent(bodyText, Encoding.UTF8, "application/json");

        HttpResponseMessage res;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(_timeoutMs);
            res = await _http.SendAsync(req, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new GardeshPayException(ex.Message, status: 0);
        }

        using (res)
        {
            var text = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            JsonElement? json = null;
            if (!string.IsNullOrEmpty(text))
            {
                try
                {
                    using var doc = JsonDocument.Parse(text);
                    json = doc.RootElement.Clone();
                }
                catch (JsonException)
                {
                    json = null;
                }
            }

            if (!res.IsSuccessStatusCode)
            {
                ProblemDetails? problem = null;
                if (json.HasValue && json.Value.ValueKind == JsonValueKind.Object)
                {
                    problem = JsonSerializer.Deserialize<ProblemDetails>(json.Value.GetRawText(), JsonOptions);
                }

                throw new GardeshPayException(
                    problem?.Detail ?? problem?.Title ?? $"HTTP {(int)res.StatusCode}",
                    status: (int)res.StatusCode,
                    code: problem?.Code,
                    correlationId: problem?.CorrelationId,
                    problem: problem,
                    bodyText: text);
            }

            if (json.HasValue && json.Value.ValueKind == JsonValueKind.Object
                && json.Value.TryGetProperty("data", out var dataEl))
            {
                return JsonSerializer.Deserialize<T>(dataEl.GetRawText(), JsonOptions)
                       ?? throw new GardeshPayException("empty response data", (int)res.StatusCode, bodyText: text);
            }

            if (!json.HasValue)
                throw new GardeshPayException("empty response", (int)res.StatusCode, bodyText: text);

            return JsonSerializer.Deserialize<T>(json.Value.GetRawText(), JsonOptions)
                   ?? throw new GardeshPayException("empty response", (int)res.StatusCode, bodyText: text);
        }
    }

    /// <summary>Drop nulls so JSON + HMAC only cover intentional fields.</summary>
    private static Dictionary<string, object?> Compact(Dictionary<string, object?> fields)
    {
        var outDict = new Dictionary<string, object?>();
        foreach (var kv in fields)
        {
            if (kv.Value is null) continue;
            outDict[kv.Key] = kv.Value;
        }
        return outDict;
    }

    public void Dispose()
    {
        if (_ownsHttp) _http.Dispose();
    }
}
