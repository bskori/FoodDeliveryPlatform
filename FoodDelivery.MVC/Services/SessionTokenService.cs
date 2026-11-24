using FoodDelivery.Models.Requests;
using FoodDelivery.Models.Responses;
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace FoodDelivery.MVC.Services
{
    public class SessionTokenService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<SessionTokenService> _logger;
        public SessionTokenService(IHttpClientFactory httpClientFactory, ILogger<SessionTokenService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<string> GetValidAccessTokenAsyc(HttpContext httpContext, CancellationToken cancellationToken)
        {
            ISession session = httpContext.Session;

            await session.LoadAsync(cancellationToken);

            // 1. Read the existing tokens
            string? accessToken = session.GetString("AccessToken");

            string? refreshToken = session.GetString("RefreshToken");

            string? expirationText = session.GetString("AccessTokenExpiresAtUtc");

            // 2. Check if the session contains everything
            if(string.IsNullOrWhiteSpace(accessToken) || string.IsNullOrWhiteSpace(refreshToken) || string.IsNullOrWhiteSpace(expirationText))
            {
                return null;
            }

            // 3. Read the stored expiration 
            bool hasValidExpiration = DateTimeOffset.TryParse(expirationText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset expiration);

            if (!hasValidExpiration)
            {
                return null;
            }

            // 4. If JWT has more than one minute left return the existing token
            if(expiration > DateTimeOffset.UtcNow.AddMinutes(1))
            {
                return accessToken;
            }

            // 5. JWT is expiring so refresh it
            try
            {
                HttpClient client = _httpClientFactory.CreateClient("FoodDeliveryAuthAPI");

                RefreshTokenRequestDto refreshRequest = new RefreshTokenRequestDto();

                refreshRequest.RefreshToken = refreshToken;

                using HttpResponseMessage respone = await client.PostAsJsonAsync("api/auth/refresh", refreshRequest, cancellationToken);

                // 6. Handle refresh failure

                if (!respone.IsSuccessStatusCode)
                {
                    if(respone.StatusCode == HttpStatusCode.Unauthorized || respone.StatusCode == HttpStatusCode.BadRequest)
                    {
                        ClearTokens(session);
                    }

                    return null;
                }

                // 7. Read new token pair

                LoginResponseDto? tokenResponse = await respone.Content.ReadFromJsonAsync<LoginResponseDto>(cancellationToken: cancellationToken);

                if(tokenResponse == null || string.IsNullOrWhiteSpace(tokenResponse.AccessToken) || string.IsNullOrWhiteSpace(tokenResponse.RefreshToken) || tokenResponse.AccessTokenExpiresAtUtc <= DateTimeOffset.UtcNow)
                {
                    ClearTokens(session);
                    return null;
                }

                // 8. Replace old token in session 

                session.SetString("AccessToken", tokenResponse.AccessToken);

                session.SetString("RefreshToken", tokenResponse.RefreshToken);

                session.SetString("AccessTokenExpiresAtUtc", tokenResponse.AccessTokenExpiresAtUtc.ToString("O"));

                // 9. Return the new JWT
                return tokenResponse.AccessToken;
            }
            catch(HttpRequestException exception)
            {
                _logger.LogWarning(exception, "Unable contact to refresh-token API");

                return null;
            }
            catch(JsonException exception)
            {
                _logger.LogWarning(exception, "Invalid refresh-token API response");
                return null;
            }
        }

        private static void ClearTokens(ISession session)
        {
            session.Remove("AccessToken");
            session.Remove("RefreshToken");
            session.Remove("AccessTokenExpiresAtUtc");
        }
    }
}
