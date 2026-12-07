using System.Collections.Generic;
using Xunit;

namespace GardeshPay.Sdk.Tests;

public class WebhookTests
{
    [Fact]
    public void Verify_AcceptsLivePayGateSignature()
    {
        const string secret = "test-secret-16chars";
        const string rawBody = "{\"paymentId\":\"p1\",\"status\":\"SUCCEEDED\"}";
        const string ts = "1698052800";
        var sig = Hmac.HmacSha256Hex(secret, ts + "." + rawBody);

        var result = Webhooks.Verify(
            secret,
            rawBody,
            new Dictionary<string, string?>
            {
                ["X-PayGate-Signature"] = "sha256=" + sig,
                ["X-PayGate-Timestamp"] = ts,
                ["X-PayGate-Event"] = "payment.succeeded",
            },
            nowSeconds: 1698052800);

        Assert.True(result.Ok);
        Assert.Equal("payment.succeeded", result.EventType);
    }

    [Fact]
    public void Verify_RejectsBadSignature()
    {
        var result = Webhooks.Verify(
            "test-secret-16chars",
            "{}",
            new Dictionary<string, string?>
            {
                ["X-PayGate-Signature"] = "sha256=deadbeef",
                ["X-PayGate-Timestamp"] = "1698052800",
            },
            nowSeconds: 1698052800);

        Assert.False(result.Ok);
        Assert.Equal("invalid signature", result.Reason);
    }

    [Fact]
    public void Verify_AcceptsPg365Header()
    {
        const string secret = "test-secret-16chars";
        const string rawBody = "{\"ok\":true}";
        const string ts = "1698052800";
        var v1 = Hmac.HmacSha256Hex(secret, ts + "." + rawBody);

        var result = Webhooks.Verify(
            secret,
            rawBody,
            new Dictionary<string, string?>
            {
                ["X-PG365-Signature"] = "t=" + ts + ",v1=" + v1,
            },
            nowSeconds: 1698052800);

        Assert.True(result.Ok);
        Assert.Equal(ts, result.Timestamp);
    }
}
