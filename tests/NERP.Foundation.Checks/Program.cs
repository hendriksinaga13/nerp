using System.Net;
using System.Reflection;
using System.Text.Json;
using NERP.Api;
using NERP.BuildingBlocks.Application;
using NERP.Domain.Shared;

namespace NERP.Foundation.Checks;

public static class Program
{
    private static int _passed;
    private static int _failed;

    public static async Task<int> Main()
    {
        Console.WriteLine("=== NERP Enterprise V3 — Phase 1 Foundation Verification ===");

        RunCheck("ARCH-001: NERP.Domain.Shared has zero AspNetCore/EFCore/WPF/Api references", CheckDomainIsolation);
        RunCheck("ARCH-002: NERP.BuildingBlocks.Application does not depend on Api or Worker", CheckApplicationIsolation);
        RunCheck("ARCH-003: Money and Quantity never use float or double", CheckNoFloatingPointMoney);
        RunCheck("DOM-001: Money enforces same currency and decimal precision", CheckMoneyInvariants);
        RunCheck("DOM-002: PagedRequest caps MaxPageSize and enforces sort allowlist", CheckPagedRequestInvariants);
        RunCheck("DOM-003: OutboxMessage preserves tenant and correlation identity", CheckOutboxMessageContract);

        await RunAsyncCheck("API-001: Live HTTP /live, /ready, /health, /api/v1/system/info, /openapi/v1.json + CorrelationId", CheckApiEndpointsAsync);

        Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }

    private static void CheckDomainIsolation()
    {
        var refs = typeof(Money).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        var forbidden = refs.Where(r =>
            r.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("PresentationFramework", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("NERP.Api", StringComparison.OrdinalIgnoreCase)).ToArray();

        AssertTrue(forbidden.Length == 0, $"Forbidden domain references found: {string.Join(", ", forbidden)}");
    }

    private static void CheckApplicationIsolation()
    {
        var refs = typeof(PagedRequest).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        var forbidden = refs.Where(r =>
            r.StartsWith("NERP.Api", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("NERP.Worker", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)).ToArray();

        AssertTrue(forbidden.Length == 0, $"Forbidden application references found: {string.Join(", ", forbidden)}");
    }

    private static void CheckNoFloatingPointMoney()
    {
        foreach (var type in new[] { typeof(Money), typeof(Quantity) })
        {
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                AssertTrue(prop.PropertyType != typeof(float) && prop.PropertyType != typeof(double),
                    $"{type.Name}.{prop.Name} must not use float/double.");
            }
        }
    }

    private static void CheckMoneyInvariants()
    {
        var a = new Money(12500.50m, "idr");
        var b = new Money(2499.50m, "IDR");
        var sum = a.Add(b);
        AssertTrue(sum.Amount == 15000.00m && sum.CurrencyCode == "IDR", "Money addition/normalization failed.");

        var threw = false;
        try
        {
            _ = a.Add(new Money(10m, "USD"));
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }

        AssertTrue(threw, "Money.Add must reject currency mismatch.");
    }

    private static void CheckPagedRequestInvariants()
    {
        var capped = new PagedRequest(page: 0, pageSize: 9999);
        AssertTrue(capped.Page == 1 && capped.PageSize == PagedRequest.MaxPageSize, "PagedRequest failed to cap page/pageSize.");

        var allowlist = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "created_at", "code" };
        var valid = new PagedRequest(1, 20, "code", true, allowlist);
        AssertTrue(valid.SortBy == "code" && valid.Descending, "PagedRequest valid sort failed.");

        var threw = false;
        try
        {
            _ = new PagedRequest(1, 20, "DROP TABLE users", false, allowlist);
        }
        catch (ArgumentException)
        {
            threw = true;
        }

        AssertTrue(threw, "PagedRequest must reject sort fields outside allowlist.");
    }

    private static void CheckOutboxMessageContract()
    {
        var tenantId = Guid.NewGuid();
        var msg = new OutboxMessage(Guid.NewGuid(), tenantId, "inventory.stock.posted", "{}", "corr-123", DateTimeOffset.UtcNow);
        AssertTrue(msg.TenantId == tenantId && msg.CorrelationId == "corr-123" && msg.AttemptCount == 0,
            "OutboxMessage contract properties mismatch.");
    }

    private static async Task CheckApiEndpointsAsync()
    {
        var app = NERP.Api.Program.BuildApplication(["--urls", "http://127.0.0.1:0"]);
        await app.StartAsync();
        try
        {
            var address = app.Urls.First();
            using var client = new HttpClient { BaseAddress = new Uri(address) };

            const string expectedCorrelation = "phase1-test-corr-001";
            foreach (var path in new[] { "/live", "/ready", "/health", "/api/v1/system/info", "/openapi/v1.json" })
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, path);
                req.Headers.Add("X-Correlation-Id", expectedCorrelation);
                using var resp = await client.SendAsync(req);
                AssertTrue(resp.StatusCode == HttpStatusCode.OK, $"GET {path} returned {(int)resp.StatusCode}.");

                var echoed = resp.Headers.TryGetValues("X-Correlation-Id", out var values) ? values.FirstOrDefault() : null;
                AssertTrue(echoed == expectedCorrelation, $"GET {path} did not echo X-Correlation-Id.");

                var body = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                if (path == "/openapi/v1.json")
                {
                    AssertTrue(doc.RootElement.GetProperty("openapi").GetString() == "3.0.3", "OpenAPI version mismatch.");
                }
                else if (path == "/api/v1/system/info")
                {
                    AssertTrue(doc.RootElement.GetProperty("product").GetString() == "NERP Enterprise V3", "System info product mismatch.");
                }
            }
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static void RunCheck(string name, Action action)
    {
        try
        {
            action();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static async Task RunAsyncCheck(string name, Func<Task> action)
    {
        try
        {
            await action();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
