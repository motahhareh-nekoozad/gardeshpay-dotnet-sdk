using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GardeshPay.Sdk;

public static class PaymentStatus
{
    public const string Created = "CREATED";
    public const string AwaitingPayment = "AWAITING_PAYMENT";
    public const string Succeeded = "SUCCEEDED";
    public const string Failed = "FAILED";
    public const string Expired = "EXPIRED";
    public const string Review = "REVIEW";
    public const string Cancelled = "CANCELLED";
}

/// <summary>Options for <see cref="GardeshPayClient"/>.</summary>
public sealed class GardeshPayOptions
{
    /// <summary>API key from the merchant portal (per gateway).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>HMAC secret shown with the API key — used to sign every request.</summary>
    public string HmacSecret { get; set; } = string.Empty;

    /// <summary>
    /// Public Merchant API base including <c>/v1</c>, e.g.
    /// <c>https://api.example.com/v1</c>
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Optional HttpClient (tests / custom handlers). Caller still owns disposal.</summary>
    public System.Net.Http.HttpClient? HttpClient { get; set; }

    /// <summary>Default timeout in milliseconds (default 30_000).</summary>
    public int TimeoutMs { get; set; } = 30_000;
}

public sealed class CreatePaymentInput
{
    public string OrderRef { get; set; } = string.Empty;

    /// <summary>Integer amount in Iranian Rials.</summary>
    public long AmountRial { get; set; }

    /// <summary>Buyer return URL after bank/checkout. Not proof of payment.</summary>
    public string ReturnUrl { get; set; } = string.Empty;

    public string? CallbackUrl { get; set; }
    public string? Description { get; set; }
    public int? ExpiresInSec { get; set; }
    public string? GatewayId { get; set; }

    /// <summary>Buyer mobile (<c>09…</c> or <c>+98…</c>); stored/normalized as <c>+98…</c>.</summary>
    public string? CustomerMobile { get; set; }

    /// <summary>Buyer display name (max 128).</summary>
    public string? CustomerFullName { get; set; }

    /// <summary>Optional idempotency key; auto-generated UUID when omitted.</summary>
    public string? IdempotencyKey { get; set; }

    public string? CorrelationId { get; set; }
}

public sealed class CreatePaymentResult
{
    [JsonPropertyName("paymentId")]
    public string PaymentId { get; set; } = string.Empty;

    [JsonPropertyName("authority")]
    public string Authority { get; set; } = string.Empty;

    [JsonPropertyName("checkoutUrl")]
    public string CheckoutUrl { get; set; } = string.Empty;

    /// <summary>Prefer this for redirect when present.</summary>
    [JsonPropertyName("startPayUrl")]
    public string? StartPayUrl { get; set; }

    [JsonPropertyName("redirectUrl")]
    public string? RedirectUrl { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("amountRial")]
    public long AmountRial { get; set; }

    [JsonPropertyName("organizationId")]
    public string? OrganizationId { get; set; }

    [JsonPropertyName("expiresAt")]
    public string? ExpiresAt { get; set; }

    [JsonPropertyName("customerMobile")]
    public string? CustomerMobile { get; set; }

    [JsonPropertyName("customerFullName")]
    public string? CustomerFullName { get; set; }
}

public sealed class PaymentResult
{
    [JsonPropertyName("paymentId")]
    public string PaymentId { get; set; } = string.Empty;

    [JsonPropertyName("authority")]
    public string? Authority { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("amountRial")]
    public long AmountRial { get; set; }

    [JsonPropertyName("orderRef")]
    public string? OrderRef { get; set; }

    [JsonPropertyName("checkoutUrl")]
    public string? CheckoutUrl { get; set; }

    [JsonPropertyName("startPayUrl")]
    public string? StartPayUrl { get; set; }

    [JsonPropertyName("expiresAt")]
    public string? ExpiresAt { get; set; }

    [JsonPropertyName("verifiedAt")]
    public string? VerifiedAt { get; set; }

    [JsonPropertyName("reviewReason")]
    public string? ReviewReason { get; set; }

    [JsonPropertyName("fraudCode")]
    public string? FraudCode { get; set; }

    [JsonPropertyName("customerMobile")]
    public string? CustomerMobile { get; set; }

    [JsonPropertyName("customerFullName")]
    public string? CustomerFullName { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class VerifyPaymentResult
{
    [JsonPropertyName("paymentId")]
    public string PaymentId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("amountRial")]
    public long AmountRial { get; set; }

    [JsonPropertyName("verifiedAt")]
    public string? VerifiedAt { get; set; }

    [JsonPropertyName("reviewReason")]
    public string? ReviewReason { get; set; }
}

public sealed class ProblemDetails
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("status")]
    public int? Status { get; set; }

    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}
