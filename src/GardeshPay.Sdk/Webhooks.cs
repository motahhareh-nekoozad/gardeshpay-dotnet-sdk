using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GardeshPay.Sdk;

/// <summary>Result of <see cref="Webhooks.Verify"/>.</summary>
public sealed class WebhookVerifyResult
{
    public bool Ok { get; init; }
    public string? Reason { get; init; }
    public string? Timestamp { get; init; }
    public string? EventType { get; init; }
}

/// <summary>
/// Verify inbound GardeshPay / PayGate365 webhooks.
/// Webhooks are <b>notifications only</b>. Always call <c>VerifyPayment</c> (or GET)
/// before fulfilling an order.
/// </summary>
public static class Webhooks
{
    /// <summary>
    /// Live notification-service signs with:
    /// <list type="bullet">
    /// <item><c>X-PayGate-Signature: sha256=&lt;hex(HMAC-SHA256(secret, $"{t}.{rawBody}"))&gt;</c></item>
    /// <item><c>X-PayGate-Timestamp: &lt;unix seconds&gt;</c></item>
    /// </list>
    /// Docs also mention <c>X-PG365-Signature: t=…,v1=…</c> — both are accepted.
    /// </summary>
    public static WebhookVerifyResult Verify(
        string secret,
        string rawBody,
        IDictionary<string, string?> headers,
        int skewSeconds = 300,
        long? nowSeconds = null)
    {
        return Verify(secret, Encoding.UTF8.GetBytes(rawBody ?? string.Empty), headers, skewSeconds, nowSeconds);
    }

    public static WebhookVerifyResult Verify(
        string secret,
        byte[] rawBody,
        IDictionary<string, string?> headers,
        int skewSeconds = 300,
        long? nowSeconds = null)
    {
        var now = nowSeconds ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var raw = Encoding.UTF8.GetString(rawBody ?? Array.Empty<byte>());

        var paygateSig = Header(headers, "X-PayGate-Signature");
        var paygateTs = Header(headers, "X-PayGate-Timestamp");
        if (!string.IsNullOrEmpty(paygateSig) && !string.IsNullOrEmpty(paygateTs))
        {
            if (!long.TryParse(paygateTs, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ts)
                || Math.Abs(now - ts) > skewSeconds)
            {
                return Fail("timestamp skew");
            }

            var expectedHex = Hmac.HmacSha256Hex(secret, paygateTs + "." + raw);
            var presented = paygateSig!;
            if (presented.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
                presented = presented.Substring("sha256=".Length).Trim();

            if (!Hmac.SafeEqualHex(expectedHex, presented))
                return Fail("invalid signature");

            return new WebhookVerifyResult
            {
                Ok = true,
                Timestamp = paygateTs,
                EventType = Header(headers, "X-PayGate-Event"),
            };
        }

        var pg365 = Header(headers, "X-PG365-Signature");
        if (!string.IsNullOrEmpty(pg365))
        {
            // Format: t=<unix>,v1=<hex>
            var parts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var piece in pg365!.Split(','))
            {
                var trimmed = piece.Trim();
                var eq = trimmed.IndexOf('=');
                if (eq <= 0) continue;
                var k = trimmed.Substring(0, eq);
                var v = trimmed.Substring(eq + 1);
                parts[k] = v;
            }

            if (!parts.TryGetValue("t", out var t) || !parts.TryGetValue("v1", out var v1)
                || string.IsNullOrEmpty(t) || string.IsNullOrEmpty(v1))
            {
                return Fail("malformed X-PG365-Signature");
            }

            if (!long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ts)
                || Math.Abs(now - ts) > skewSeconds)
            {
                return Fail("timestamp skew");
            }

            var expected = Hmac.HmacSha256Hex(secret, t + "." + raw);
            if (!Hmac.SafeEqualHex(expected, v1))
                return Fail("invalid signature");

            return new WebhookVerifyResult { Ok = true, Timestamp = t };
        }

        return Fail("missing webhook signature headers");
    }

    private static WebhookVerifyResult Fail(string reason) =>
        new WebhookVerifyResult { Ok = false, Reason = reason };

    private static string? Header(IDictionary<string, string?> headers, string name)
    {
        if (headers.TryGetValue(name, out var direct) && !string.IsNullOrEmpty(direct))
            return direct;
        if (headers.TryGetValue(name.ToLowerInvariant(), out var lower) && !string.IsNullOrEmpty(lower))
            return lower;

        foreach (var kv in headers)
        {
            if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        }

        return null;
    }
}
