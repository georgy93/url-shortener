// With nullable disabled, minimal APIs count a body parameter as optional and bind an empty body as null.
#nullable enable

namespace UrlShortener.Web.Endpoints;

using Application.Common.Dtos;
using Application.Features.ShortUrls.GetByCode;
using Application.Features.ShortUrls.Resolve;
using Application.Features.ShortUrls.Shorten;
using Infrastructure.RateLimiting;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

internal static class ShortUrlEndpoints
{
    private const string Tag = "Short URLs";

    extension(IEndpointRouteBuilder app)
    {
        public IEndpointRouteBuilder MapShortUrlEndpoints()
        {
            app.MapPost(ApiRoutes.ShortUrls.Shorten, ShortenAsync)
                .WithTags(Tag)
                .WithName("ShortenUrl")
                .WithSummary("Shortens a URL")
                .WithDescription("Without an alias a random 7-character base62 code is generated. The Location header points to the short URL's details.")
                .RequireRateLimiting(RateLimitPolicies.Shortening)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status409Conflict)
                .ProducesProblem(StatusCodes.Status429TooManyRequests);

            app.MapGet(ApiRoutes.ShortUrls.Get, GetAsync)
                .WithTags(Tag)
                .WithName("GetShortUrl")
                .WithSummary("Gets a short URL's details, also once it has expired")
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status429TooManyRequests);

            app.MapGet(ApiRoutes.Redirect, RedirectAsync)
                .WithTags(Tag)
                .WithName("FollowShortUrl")
                .WithSummary("Redirects to the short URL's target")
                .WithDescription("302 Found, not 301: browsers cache a permanent redirect for good and would keep following it after the short URL expires.")
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status410Gone)
                .ProducesProblem(StatusCodes.Status429TooManyRequests);

            return app;
        }
    }

    private static async Task<Created<ShortUrlDto>> ShortenAsync(ShortenUrlCommand command, ISender sender, CancellationToken cancellationToken)
    {
        var shortUrl = await sender.Send(command, cancellationToken);
        var location = ApiRoutes.ShortUrls.GetFor(shortUrl.Code);

        return TypedResults.Created($"/{location}", shortUrl);
    }

    private static async Task<Ok<ShortUrlDto>> GetAsync(string code, ISender sender, CancellationToken cancellationToken)
    {
        var shortUrl = await sender.Send(new GetShortUrlQuery(code), cancellationToken);

        return TypedResults.Ok(shortUrl);
    }

    private static async Task<RedirectHttpResult> RedirectAsync(string code, ISender sender, CancellationToken cancellationToken)
    {
        var originalUrl = await sender.Send(new ResolveShortUrlQuery(code), cancellationToken);

        return TypedResults.Redirect(originalUrl, permanent: false);
    }
}
