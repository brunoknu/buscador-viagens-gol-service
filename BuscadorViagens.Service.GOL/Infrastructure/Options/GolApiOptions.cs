namespace BuscadorViagens.Service.GOL.Infrastructure.Options;

public class GolApiOptions
{
    public const string SectionName = "GolApi";

    public string BaseUrl { get; set; } = string.Empty;
    public string FlightsPath { get; set; } = string.Empty;
    public string OriginHeader { get; set; } = string.Empty;
    public string RefererHeader { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;

    public string AuthorizationBearer { get; set; } = string.Empty;
    public string CookieHeader { get; set; } = string.Empty;
    public string XJSessionId { get; set; } = string.Empty;
    public string XSabreCookieEncoded { get; set; } = string.Empty;
}