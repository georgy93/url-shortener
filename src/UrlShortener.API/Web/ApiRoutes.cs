namespace UrlShortener.Web;

using Routing;

public static class ApiRoutes
{
    public const string Root = "api";
    public const string Version = "v1";
    public const string Base = Root + "/" + Version;

    private const string Code = "{code:" + ShortCodeRouteConstraint.Name + "}";

    public const string Redirect = Code;

    public static class ShortUrls
    {
        private const string ShortUrlsBase = Base + "/short-urls";

        public const string Shorten = ShortUrlsBase;
        public const string Get = ShortUrlsBase + "/" + Code;

        public static string GetFor(string code) => Get.Replace(ApiRoutes.Code, code);
    }
}