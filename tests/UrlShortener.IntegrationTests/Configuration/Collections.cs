namespace UrlShortener.IntegrationTests.Configuration;

using Xunit;

[CollectionDefinition]
public sealed class ShortUrlsCollection : ICollectionFixture<TestHost>;

[CollectionDefinition]
public sealed class CachingCollection : ICollectionFixture<TestHost>;

[CollectionDefinition]
public sealed class HostingCollection : ICollectionFixture<TestHost>;

[CollectionDefinition]
public sealed class RateLimitingCollection : ICollectionFixture<RateLimitingTestHost>;

[CollectionDefinition]
public sealed class ExpiryCollection : ICollectionFixture<ExpiryTestHost>;

[CollectionDefinition]
public sealed class ShortCodeCollisionsCollection : ICollectionFixture<ScriptedCodesTestHost>;
