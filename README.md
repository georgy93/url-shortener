# URL Shortener

A .NET 11 minimal API that turns long URLs into short ones, with Postgres for storage and Redis for caching and rate limiting.

## Running it

| How | Command | API |
|---|---|---|
| Visual Studio | Set **docker-compose** as the startup project, F5 | https://localhost:5081/swagger |
| Command line | `docker compose up --build` | https://localhost:5081/swagger |
| API from the IDE, stores in Docker | `docker compose up -d postgres redis`, then run **UrlShortener.API** | https://localhost:5081/swagger |

HTTP on `localhost:5080` redirects to HTTPS on `5081`. HTTPS uses the ASP.NET Core development certificate; the containers read it from `%USERPROFILE%\.aspnet\https\aspnetapp.pfx`. If that file doesn't exist yet, export and trust it once:

```
dotnet dev-certs https -ep "$env:USERPROFILE\.aspnet\https\aspnetapp.pfx" -p "password!1234"
dotnet dev-certs https --trust
```

Postgres listens on `localhost:5433` (user and password `postgres`), Redis on `localhost:6381`. The database schema is migrated on start-up.

## Endpoints

| Method | Path | |
|---|---|---|
| POST | `/api/v1/short-urls` | Shortens `originalUrl`, optionally with your own `alias` and an `expiresAt`. 201, or 400 / 409 alias taken / 429 |
| GET | `/api/v1/short-urls/{code}` | The short URL's details, also after it expired. 200 / 404 |
| GET | `/{code}` | Redirects with **302 Found**. 404 unknown / 410 expired |
| GET | `/health` | Postgres and Redis health. Not rate limited |

302 rather than 301: browsers cache a permanent redirect for good, so they would keep following it after the short URL expires, and no visit would reach the service.

## How it works

**Codes** are 7 random base62 characters (`0-9A-Za-z`, 62^7 ≈ 3.5 trillion) from a cryptographic random number generator. They are random rather than counted so they can't be guessed or enumerated and don't reveal how many links exist, and so that instances never need to coordinate. Postgres' primary key decides uniqueness: the insert itself is the check, so two instances that draw the same code at once can't both win; the loser draws again, up to 5 times. Aliases are 3 to 32 letters, digits, `-` or `_`, case-sensitive.

**Caching** uses FusionCache as `HybridCache`: memory first, then Redis, shared by every instance. A short URL never changes once created, so no instance needs to be told to drop an entry and there is no backplane. Expiry is checked against the clock on every redirect, not by the cache. Unknown codes are not cached, so an alias works the moment it is created. If Postgres goes down, cached links keep redirecting for up to a day.

**Rate limiting** is a fixed window per client IP address, counted in Redis so all instances share one budget: 120 requests a minute across the API and 10 shortenings a minute on top. Responses carry `RateLimit-Policy` and `RateLimit` headers, and 429s a `Retry-After`. If Redis is unreachable, requests are let through.

**Structure** is Clean Architecture in folders of one project: `Domain`, `Application` (MediatR commands and queries, FluentValidation), `Infrastructure` (EF Core for writes, Dapper for reads, one Npgsql connection pool shared by both, Redis), `Web` (endpoints, exception handling). Architecture tests keep the layers' dependencies pointing inwards.

## Tests

```
dotnet test --project tests/UrlShortener.UnitTests
dotnet test --project tests/UrlShortener.IntegrationTests
```

The integration tests need Docker running: they start Postgres and Redis with Testcontainers and call the API over HTTP as a client would, including running a second instance of the API to check caching, rate limiting and code collisions across instances.
