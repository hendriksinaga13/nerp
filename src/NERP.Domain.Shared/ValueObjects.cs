namespace NERP.Domain.Shared;

/// <summary>
/// Immutable monetary value object. Always uses <see cref="decimal"/> — never float or double.
/// </summary>
public readonly record struct Money
{
    public decimal Amount { get; }
    public string CurrencyCode { get; }

    public Money(decimal amount, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
        {
            throw new ArgumentException("Currency code must be a 3-letter ISO 4217 code.", nameof(currencyCode));
        }

        Amount = amount;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
    }

    public static Money Zero(string currencyCode) => new(0m, currencyCode);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, CurrencyCode);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, CurrencyCode);
    }

    public Money Round(int decimals = 2, MidpointRounding mode = MidpointRounding.AwayFromZero) =>
        new(Math.Round(Amount, decimals, mode), CurrencyCode);

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(CurrencyCode, other.CurrencyCode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Cannot combine monetary amounts with different currencies: {CurrencyCode} vs {other.CurrencyCode}.");
        }
    }
}

/// <summary>
/// Immutable stock/transaction quantity value object using <see cref="decimal"/>.
/// </summary>
public readonly record struct Quantity
{
    public decimal Value { get; }
    public string UnitCode { get; }

    public Quantity(decimal value, string unitCode)
    {
        if (string.IsNullOrWhiteSpace(unitCode))
        {
            throw new ArgumentException("Unit code is required.", nameof(unitCode));
        }

        Value = value;
        UnitCode = unitCode.Trim().ToUpperInvariant();
    }
}

public sealed record DomainError(string Code, string Message);

public sealed class Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public DomainError? Error { get; }

    private Result(bool isSuccess, T? value, DomainError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(string code, string message) =>
        new(false, default, new DomainError(code, message));
}

public sealed record OutboxMessage(
    Guid Id,
    Guid TenantId,
    string EventType,
    string PayloadJson,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc,
    int AttemptCount = 0,
    DateTimeOffset? ProcessedAtUtc = null,
    string? LastError = null);

/// <summary>
/// Deterministic derivation helper for child/line/reversal idempotency keys bounded to PostgreSQL VARCHAR(128).
/// Preserves human-readable keys when within limit and hashes deterministically with SHA-256 on overflow.
/// </summary>
public static class IdempotencyKeyHelper
{
    public const int DefaultMaxLength = 128;

    public static string Derive(string baseKey, string suffix, int maxLength = DefaultMaxLength)
    {
        if (maxLength < 64)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLength), "Max length must be at least 64 characters.");
        }

        var normalizedBase = (baseKey ?? string.Empty).Trim();
        var normalizedSuffix = (suffix ?? string.Empty).Trim();
        var raw = string.IsNullOrEmpty(normalizedSuffix)
            ? normalizedBase
            : string.IsNullOrEmpty(normalizedBase)
                ? normalizedSuffix
                : $"{normalizedBase}:{normalizedSuffix}";

        if (raw.Length <= maxLength)
        {
            return raw;
        }

        var hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(raw)))
            .ToLowerInvariant();
        var prefixBudget = maxLength - hash.Length - 1;
        if (prefixBudget <= 0)
        {
            return hash[..maxLength];
        }

        var safePrefix = raw[..Math.Min(prefixBudget, raw.Length)];
        return $"{safePrefix}:{hash}";
    }
}
