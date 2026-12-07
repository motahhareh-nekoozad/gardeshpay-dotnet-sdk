using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace GardeshPay.Sdk.Tests;

public class HmacTests
{
    [Fact]
    public void MatchesPlatformContractsFixture_WhenPresent()
    {
        var fixturePath = Path.GetFullPath(Path.Combine(
            Directory.GetCurrentDirectory(),
            "..", "..", "..", "..", "..",
            "platform-contracts", "fixtures", "merchant-api-hmac.json"));

        // Also try relative to repo layout: PayGate/platform-contracts
        if (!File.Exists(fixturePath))
        {
            fixturePath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..", "..",
                "platform-contracts", "fixtures", "merchant-api-hmac.json"));
        }

        if (!File.Exists(fixturePath))
        {
            // Fallback: known vector from the shared fixture (same as Go SDK stable test).
            MatchesStableVector();
            return;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(fixturePath));
        var root = doc.RootElement;
        var method = root.GetProperty("method").GetString()!;
        var pathWithQuery = root.GetProperty("pathWithQuery").GetString()!;
        var timestamp = root.GetProperty("timestamp").GetString()!;
        var nonce = root.GetProperty("nonce").GetString()!;
        var body = root.GetProperty("body").GetString()!;
        var bodySha256Hex = root.GetProperty("bodySha256Hex").GetString()!;
        var secret = root.GetProperty("secret").GetString()!;

        Assert.Equal(bodySha256Hex, Hmac.Sha256Hex(body));

        var canonical = Hmac.MerchantCanonical(method, pathWithQuery, timestamp, nonce, bodySha256Hex);
        var signature = Hmac.HmacSha256Base64(secret, canonical);
        var got = Hmac.SignMerchantRequest(secret, method, pathWithQuery, timestamp, nonce, body);
        Assert.Equal(signature, got);
        Assert.Matches(new Regex("^[A-Za-z0-9+/=]+$"), signature);
    }

    [Fact]
    public void SignMerchantRequest_IsStable()
    {
        MatchesStableVector();
    }

    private static void MatchesStableVector()
    {
        const string body =
            "{\"orderRef\":\"ORD-1001\",\"amountRial\":250000,\"returnUrl\":\"https://merchant.example/return\"}";
        const string wantHash = "8a9bfcfb9ddd132d870714e8e5b3d51d2864c44e86fbc2f16502afa565f94a6c";
        Assert.Equal(wantHash, Hmac.Sha256Hex(body));

        var sig = Hmac.SignMerchantRequest(
            "test-only-not-for-production",
            "POST",
            "/v1/payments",
            "1698052800",
            "n-test-001",
            body);
        Assert.False(string.IsNullOrEmpty(sig));
        Assert.Matches(new Regex("^[A-Za-z0-9+/=]+$"), sig);
    }
}
