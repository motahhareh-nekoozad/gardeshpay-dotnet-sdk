using System;
using System.Security.Cryptography;
using System.Text;

namespace GardeshPay.Sdk;

/// <summary>
/// Merchant API HMAC helpers (must match Node / Java <c>HmacSigner</c>).
/// </summary>
public static class Hmac
{
    /// <summary>SHA-256 hex of UTF-8 body (empty string when body is empty).</summary>
    public static string Sha256Hex(string? body)
    {
        return Sha256Hex(Encoding.UTF8.GetBytes(body ?? string.Empty));
    }

    /// <summary>SHA-256 hex of raw bytes.</summary>
    public static string Sha256Hex(byte[] body)
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(body ?? Array.Empty<byte>());
        return ToHex(hash);
    }

    /// <summary>
    /// Merchant API canonical string:
    /// <c>METHOD\nPATH?QUERY\nTIMESTAMP\nNONCE\nSHA256_HEX(body)</c>
    /// </summary>
    public static string MerchantCanonical(
        string method,
        string pathWithQuery,
        string timestamp,
        string nonce,
        string bodySha256Hex)
    {
        return string.Join("\n", new[] { method, pathWithQuery, timestamp, nonce, bodySha256Hex });
    }

    /// <summary>Base64(HMAC-SHA256(secret, canonical)) — value for <c>X-Signature</c>.</summary>
    public static string HmacSha256Base64(string secret, string canonical)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var digest = hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToBase64String(digest);
    }

    /// <summary>Hex(HMAC-SHA256(secret, message)) — used for live webhook signatures.</summary>
    public static string HmacSha256Hex(string secret, string message)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var digest = hmac.ComputeHash(Encoding.UTF8.GetBytes(message));
        return ToHex(digest);
    }

    public static string SignMerchantRequest(
        string secret,
        string method,
        string pathWithQuery,
        string timestamp,
        string nonce,
        string body)
    {
        var bodyHash = Sha256Hex(body ?? string.Empty);
        var canonical = MerchantCanonical(
            method.ToUpperInvariant(),
            pathWithQuery,
            timestamp,
            nonce,
            bodyHash);
        return HmacSha256Base64(secret, canonical);
    }

    public static string NewNonce() => "n-" + Guid.NewGuid().ToString("D");

    public static string NewIdempotencyKey() => Guid.NewGuid().ToString("D");

    public static string UnixSeconds(DateTimeOffset? now = null)
    {
        var t = now ?? DateTimeOffset.UtcNow;
        return ((long)t.ToUnixTimeSeconds()).ToString();
    }

    public static bool SafeEqualHex(string a, string b)
    {
        if (a is null || b is null) return false;
        var left = Encoding.UTF8.GetBytes(a);
        var right = Encoding.UTF8.GetBytes(b);
        if (left.Length != right.Length) return false;
#if NET8_0_OR_GREATER
        return CryptographicOperations.FixedTimeEquals(left, right);
#else
        var diff = 0;
        for (var i = 0; i < left.Length; i++)
            diff |= left[i] ^ right[i];
        return diff == 0;
#endif
    }

    private static string ToHex(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes)
            sb.Append(b.ToString("x2"));
        return sb.ToString();
    }
}
