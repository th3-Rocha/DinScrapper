using System.Net;
using Jobnator.Api.Auth;
using Jobnator.Infrastructure;
using Jobnator.Infrastructure.Pairing;
using Microsoft.Extensions.Options;

namespace Jobnator.Api.Endpoints;

public static class PairingEndpoints
{
    public static void MapPairingEndpoints(this IEndpointRouteBuilder app)
    {
        // Opened in a desktop browser: /pair?key=<token>. Shows the QR the phone scans.
        app.MapGet("/pair", (string? key, HttpContext http, IOptions<JobnatorOptions> options) =>
            {
                var token = options.Value.ApiToken;
                if (!ApiTokenAuthenticationHandler.TokenMatches(key, token))
                    return Results.Unauthorized();

                var serverUrl = ResolveServerUrl(options.Value.PublicUrl, http.Request);
                var png = PairingLink.ToPng(PairingLink.Build(serverUrl, token));

                // The token is in this page's URL and QR: keep it out of caches and referrers.
                http.Response.Headers.CacheControl = "no-store";
                http.Response.Headers["Referrer-Policy"] = "no-referrer";

                var text = PageText.For(http.Request.Headers.AcceptLanguage.ToString());
                return Results.Content(RenderPage(text, serverUrl, Convert.ToBase64String(png)), "text/html; charset=utf-8");
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
    }

    public static string ResolveServerUrl(string? publicUrl, HttpRequest request)
    {
        if (!string.IsNullOrWhiteSpace(publicUrl)) return publicUrl.TrimEnd('/');

        var host = request.Host.Host;
        // "localhost" means nothing to the phone: swap in the LAN address of this machine.
        if (host is "localhost" or "127.0.0.1" or "::1" or "[::1]" && LocalNetwork.FindLanIPv4() is { } lanIp)
            host = lanIp;

        var port = request.Host.Port is { } p ? $":{p}" : "";
        return $"{request.Scheme}://{host}{port}";
    }

    private static string RenderPage(PageText t, string serverUrl, string pngBase64) => $$"""
        <!doctype html>
        <html lang="{{t.Lang}}">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="referrer" content="no-referrer">
          <title>Jobnator</title>
          <style>
            body { margin: 0; min-height: 100vh; display: grid; place-items: center; background: #0b0b0c; color: #f2f2f2; font-family: system-ui, sans-serif; }
            main { text-align: center; padding: 16px; max-width: 420px; }
            img { width: min(320px, 80vw); background: #fff; padding: 12px; border-radius: 12px; }
            code { color: #9ca3af; word-break: break-all; }
          </style>
        </head>
        <body>
          <main>
            <h1>{{t.Title}}</h1>
            <p>{{t.Instructions}}</p>
            <img alt="QR" src="data:image/png;base64,{{pngBase64}}">
            <p><code>{{WebUtility.HtmlEncode(serverUrl)}}</code></p>
            <p><small>{{t.Warning}}</small></p>
          </main>
        </body>
        </html>
        """;

    private sealed record PageText(string Lang, string Title, string Instructions, string Warning)
    {
        public static PageText For(string acceptLanguage)
        {
            var lang = acceptLanguage.Split(',').Select(l => l.Split(';')[0].Trim().ToLowerInvariant()).FirstOrDefault() ?? "";
            if (lang.StartsWith("pt"))
                return new("pt-BR", "Parear o celular", "Abra o Jobnator no celular e escaneie este código.", "Este código dá acesso total ao seu servidor. Não compartilhe.");
            if (lang.StartsWith("it"))
                return new("it", "Associa il telefono", "Apri Jobnator sul telefono e scansiona questo codice.", "Questo codice dà accesso completo al tuo server. Non condividerlo.");
            return new("en", "Pair your phone", "Open Jobnator on your phone and scan this code.", "This code gives full access to your server. Don't share it.");
        }
    }
}
