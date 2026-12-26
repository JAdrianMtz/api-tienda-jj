using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace ApiTienda.IntegrationTests.Helpers;

public static class HttpResponseAssertions
{
    public static void AssertRefreshTokenCookieCreated(
        HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues(
            HeaderNames.SetCookie,
            out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(
            cookieHeaders.ToList());

        var refreshTokenCookie = parsedCookies
            .FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.False(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.True(refreshTokenCookie.HttpOnly);
        Assert.Equal(SameSiteMode.Strict, refreshTokenCookie.SameSite);
        Assert.Equal("/", refreshTokenCookie.Path.ToString());
        Assert.NotNull(refreshTokenCookie.Expires);
    }

    public static void AssertRefreshTokenCookieDeleted(
        HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues(
            HeaderNames.SetCookie,
            out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(
            cookieHeaders.ToList());

        var refreshTokenCookie = parsedCookies
            .FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.True(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, refreshTokenCookie.Expires); // 01 Jan 1970 00:00:00 GMT
    }
}
