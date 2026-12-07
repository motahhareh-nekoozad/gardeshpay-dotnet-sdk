using System;

namespace GardeshPay.Sdk;

/// <summary>Thrown when a Merchant API HTTP call fails.</summary>
public sealed class GardeshPayException : Exception
{
    public int Status { get; }
    public string? Code { get; }
    public string? CorrelationId { get; }
    public ProblemDetails? Problem { get; }
    public string? BodyText { get; }

    public GardeshPayException(
        string message,
        int status,
        string? code = null,
        string? correlationId = null,
        ProblemDetails? problem = null,
        string? bodyText = null)
        : base(message)
    {
        Status = status;
        Code = code;
        CorrelationId = correlationId;
        Problem = problem;
        BodyText = bodyText;
    }
}
