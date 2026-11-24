using FoodDelivery.MVC.Services;
using System.Net.Http.Headers;

namespace FoodDelivery.MVC.Handlers
{
    public class JwtTokenHandler : DelegatingHandler
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly SessionTokenService _sessionTokenService;
        private readonly IConfiguration _configuration;
        public JwtTokenHandler(IHttpContextAccessor httpContextAccessor, SessionTokenService sessionTokenService, IConfiguration configuration)
        {
            _httpContextAccessor = httpContextAccessor;
            _sessionTokenService = sessionTokenService;
            _configuration = configuration;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            //1. Get the current MVC http context
            HttpContext? httpContext = _httpContextAccessor.HttpContext;

            if(httpContext == null || httpContext.User.Identity?.IsAuthenticated != true)
            {
                return await base.SendAsync(request, cancellationToken);
            }

            // 2. Identity the trusted API destination
            string? baseUrl = _configuration["ApiSettings:BaseUrl"];

            bool hasValidApiUrl = Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? trustedApi);

            Uri? requestUrl = request.RequestUri;

            if(!hasValidApiUrl || trustedApi == null || requestUrl == null || !requestUrl.IsAbsoluteUri || requestUrl.Scheme != Uri.UriSchemeHttps || requestUrl.Scheme != trustedApi.Scheme || !string.Equals(requestUrl.Host, trustedApi.Host, StringComparison.OrdinalIgnoreCase) || requestUrl.Port != trustedApi.Port)
            {
                return await base.SendAsync(request, cancellationToken);
            }

            //3. Do not refresh logic for login calls
            if(requestUrl.AbsolutePath.StartsWith("/api/auth/", StringComparison.OrdinalIgnoreCase))
            {
                return await base.SendAsync(request, cancellationToken);
            }

            //4. Get the current JWT
            //refreshing it first when necessary

            string? accessToken = await _sessionTokenService.GetValidAccessTokenAsyc(httpContext, cancellationToken);

            //5. Attach the valid token
            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            }

            //6. Continue the API request
            return await base.SendAsync(request, cancellationToken);
        }
    }
}
