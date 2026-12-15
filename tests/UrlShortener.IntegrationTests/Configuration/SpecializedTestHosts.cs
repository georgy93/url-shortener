namespace UrlShortener.IntegrationTests.Configuration;

using Application.Interfaces;
using Domain.ShortUrls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

public sealed class RateLimitingTestHost(ContainersFixture containers) : TestHost(containers)
{
    public const int GlobalPermitLimit = 6;
    public const int ShorteningPermitLimit = 3;
    public const int WindowSeconds = 60;

    protected override void ConfigureSettings(IDictionary<string, string> settings)
    {
        var window = TimeSpan.FromSeconds(WindowSeconds);
        var windowSetting = window.ToString();

        settings["RateLimiting:GlobalPerIp:PermitLimit"] = GlobalPermitLimit.ToString();
        settings["RateLimiting:GlobalPerIp:Window"] = windowSetting;
        settings["RateLimiting:Shortening:PermitLimit"] = ShorteningPermitLimit.ToString();
        settings["RateLimiting:Shortening:Window"] = windowSetting;
    }
}

public sealed class ExpiryTestHost(ContainersFixture containers) : TestHost(containers)
{
    public FakeTimeProvider Time { get; } = new(StartOfCurrentSecond());

    protected override void ConfigureServices(IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Time));

    // Whole seconds, so expiries computed from it survive Postgres' microsecond precision unchanged.
    private static DateTimeOffset StartOfCurrentSecond()
    {
        var now = DateTimeOffset.UtcNow;
        var seconds = now.ToUnixTimeSeconds();

        return DateTimeOffset.FromUnixTimeSeconds(seconds);
    }
}

// Every instance made with CreateAnotherInstance draws from the same script.
public sealed class ScriptedCodesTestHost(ContainersFixture containers) : TestHost(containers)
{
    public ScriptedShortCodeGenerator Codes { get; } = new();

    protected override void ConfigureServices(IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Singleton<IShortCodeGenerator>(Codes));
}

public sealed class ScriptedShortCodeGenerator : IShortCodeGenerator
{
    private readonly ConcurrentQueue<string> _codes = new();

    public int Remaining => _codes.Count;

    /// <summary>The codes to hand out next, in order, replacing any left over from an earlier test.</summary>
    public void Script(params string[] codes)
    {
        _codes.Clear();

        foreach (var code in codes)
            _codes.Enqueue(code);
    }

    public ShortCode NewCode() => _codes.TryDequeue(out var code)
        ? ShortCode.Create(code)
        : throw new InvalidOperationException("The test scripted no more codes.");
}
