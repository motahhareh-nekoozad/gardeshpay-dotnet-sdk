# GardeshPay .NET SDK (`GardeshPay.Sdk`)

Official **.NET / C# SDK** for the **GardeshPay Merchant API**.

It wraps the payment APIs merchants call from their backend: create → redirect buyer → verify before fulfill, with **API key + HMAC-SHA256** request signing (and webhook signature helpers).

Structure mirrors the Node SDK (`gardeshpay-sdk`): `Hmac`, types, `GardeshPayException`, `GardeshPayClient`, `Webhooks`.

```bash
dotnet add package GardeshPay.Sdk
```

> **Server-side only.** Never put `ApiKey` / `HmacSecret` in browser or mobile client code.

---

## What this package does

| You call | SDK does |
|----------|----------|
| `CreatePaymentAsync(...)` | `POST /v1/payments` + HMAC headers + idempotency |
| `VerifyPaymentAsync(id)` | `POST /v1/payments/{id}/verify` (fulfillment gate) |
| `GetPaymentAsync(id)` | `GET /v1/payments/{id}` |
| `Webhooks.Verify(...)` | Check inbound webhook HMAC (notification only) |

Same HTTP API as cURL / OpenAPI / Node SDK — just less boilerplate.

---

## Quick start

```csharp
using GardeshPay.Sdk;

using var gp = new GardeshPayClient(new GardeshPayOptions
{
    ApiKey = Environment.GetEnvironmentVariable("GARDESHPAY_API_KEY")!,
    HmacSecret = Environment.GetEnvironmentVariable("GARDESHPAY_HMAC_SECRET")!,
    BaseUrl = Environment.GetEnvironmentVariable("GARDESHPAY_BASE_URL")!, // e.g. https://api.example.com/v1
});

// 1) Create payment
var payment = await gp.CreatePaymentAsync(new CreatePaymentInput
{
    OrderRef = "ORD-1001",
    AmountRial = 250_000,
    ReturnUrl = "https://shop.example.com/return",
    Description = "Order 1001",
    CustomerMobile = "09121234567",
    CustomerFullName = "Mina Karimi",
});

// 2) Redirect the buyer
var redirectTo = payment.StartPayUrl ?? payment.CheckoutUrl;
// return Redirect(redirectTo);

// 3) On returnUrl — ALWAYS verify before fulfill
var verified = await gp.VerifyPaymentAsync(payment.PaymentId);
if (verified.Status == PaymentStatus.Succeeded)
{
    // ship / unlock order
}
```

---

## Auth (HMAC)

Every request is signed as:

```text
METHOD\nPATH?QUERY\nTIMESTAMP\nNONCE\nSHA256_HEX(body)
X-Signature = Base64(HMAC-SHA256(hmacSecret, canonical))
```

Headers sent automatically:

- `X-Api-Key`
- `X-Timestamp` (unix seconds)
- `X-Nonce`
- `X-Signature`
- `Idempotency-Key` on create / verify

Get keys from the merchant portal after your gateway is **ACTIVE** (API keys page).

---

## Webhooks (optional notifications)

Webhooks are **not** proof of payment. Always `VerifyPaymentAsync` (or GET status) before fulfill.

```csharp
using GardeshPay.Sdk;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("webhooks/gardeshpay")]
public class GardeshPayWebhookController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Post()
    {
        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync();

        var headers = Request.Headers.ToDictionary(
            h => h.Key,
            h => (string?)h.Value.ToString());

        var result = Webhooks.Verify(
            Environment.GetEnvironmentVariable("GARDESHPAY_WEBHOOK_SECRET")!,
            rawBody,
            headers);

        if (!result.Ok) return Unauthorized(result.Reason);

        // enqueue background VerifyPaymentAsync(paymentId) — then fulfill
        return Ok();
    }
}
```

Configure the webhook URL + secret on the gateway settings page in the portal.

---

## API reference

### `new GardeshPayClient(options)`

| Option | Required | Description |
|--------|----------|-------------|
| `ApiKey` | yes | Portal API key (`pk_…`) |
| `HmacSecret` | yes | HMAC secret for that key |
| `BaseUrl` | yes | Base URL **including** `/v1` |
| `TimeoutMs` | no | Default `30000` |
| `HttpClient` | no | Custom client (tests) |

### `CreatePaymentAsync(input)`

| Field | Required | Notes |
|-------|----------|-------|
| `OrderRef` | yes | Your order id |
| `AmountRial` | yes | Integer Rials |
| `ReturnUrl` | yes | Buyer browser return (not proof) |
| `CallbackUrl` | no | Optional webhook override if allowed |
| `Description` | no | max 256 |
| `ExpiresInSec` | no | 60–86400 |
| `GatewayId` | no | UUID when API key is not gateway-bound |
| `CustomerMobile` | no (recommended) | `09…` or `+98…` |
| `CustomerFullName` | no | max 128 |
| `IdempotencyKey` | no | Auto UUID if omitted |

Returns `PaymentId`, `Authority`, `CheckoutUrl`, `StartPayUrl` (when present), `Status`, …

### `VerifyPaymentAsync(paymentId)`

Fulfill only when `Status == "SUCCEEDED"`. Safe to retry (idempotent).

### `GetPaymentAsync(paymentId)`

Read current payment status (not a substitute for `VerifyPaymentAsync` before fulfill).

### Errors

Failed HTTP calls throw `GardeshPayException` with `Status`, optional `Code` / `CorrelationId`, and problem-details when present.

---

## Payment flow

```text
Merchant backend                 GardeshPay API              Buyer
     |-- CreatePaymentAsync ----->|                           |
     |<-- paymentId + URLs -------|                           |
     |--------- redirect buyer ------------------------------>|
     |                           |<-- pay at bank/checkout ---|
     |<-- returnUrl?paymentId ----|                           |
     |-- VerifyPaymentAsync ----->|                           |
     |<-- SUCCEEDED / … ----------|                           |
     |-- fulfill order -----------|                           |
```

Optional: webhook `payment.succeeded` may arrive in parallel — still verify.

---

## Targets

- `net8.0`
- `netstandard2.0` (compatible with .NET Framework 4.6.1+ / .NET Core 2.0+)

---

## Development

```bash
dotnet restore
dotnet test
dotnet pack -c Release
```

---

## Security checklist

- [ ] Store secrets in env / secret manager — never in git or frontend
- [ ] Use HTTPS `ReturnUrl` / webhook URL
- [ ] Treat `ReturnUrl` query as a hint only
- [ ] Treat webhook as a hint only
- [ ] Fulfill only after `VerifyPaymentAsync` → `SUCCEEDED`
- [ ] Use unique `OrderRef` / idempotency keys

---

## License

MIT © GardeshPay
