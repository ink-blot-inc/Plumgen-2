using System.Net;

namespace Plumgen.App.Export;

/// <summary>only github's release asset cdn may receive a redirected request.</summary>
internal sealed class GitHubHandler : DelegatingHandler
{
    public GitHubHandler() : base(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    {
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is not (HttpStatusCode.Redirect or HttpStatusCode.TemporaryRedirect or HttpStatusCode.SeeOther))
        {
            return response;
        }
        Uri? url = response.Headers.Location;
        response.Dispose();
        if (request.RequestUri?.Host != "github.com" || url is not { IsAbsoluteUri: true, Scheme: "https",
            IsDefaultPort: true, UserInfo.Length: 0, Host: "release-assets.githubusercontent.com" or "objects.githubusercontent.com" })
        {
            throw new HttpRequestException("Unexpected GitHub download redirect.");
        }
        using var download = new HttpRequestMessage(HttpMethod.Get, url);
        return await base.SendAsync(download, cancellationToken).ConfigureAwait(false);
    }
}
