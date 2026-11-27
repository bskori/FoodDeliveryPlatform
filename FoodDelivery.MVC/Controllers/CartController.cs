using FoodDelivery.Models.Responses;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text.Json;

namespace FoodDelivery.MVC.Controllers
{
    public class CartController : BaseController
    {
        private const string CartCookieName = "FoodDelivery.CartId";

        private readonly IDataProtector _protector;
        private readonly IWebHostEnvironment _environment;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<CartController> _logger;

        public CartController(IDataProtectionProvider dataProtectionProvider, IWebHostEnvironment environment, ILogger<CartController> logger, IHttpClientFactory httpClientFactory)
        {
            _protector = dataProtectionProvider.CreateProtector("FoodDelivery.MVC.CartId.v1");
            _environment = environment;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            string cartId = GetOrCreateCartId();

            //Display the cart id only in development
            if (_environment.IsDevelopment())
            {
                ViewBag.CartId = cartId;
            }

            CartResponseDto? cart = null;

            try
            {
                HttpClient client = _httpClientFactory.CreateClient("FoodDeliveryAPI");

                HttpResponseMessage response = await client.GetAsync($"api/cart/{cartId}");

                if (response.IsSuccessStatusCode)
                {
                    string jsonResponse = await response.Content.ReadAsStringAsync();

                    JsonSerializerOptions jsonOptions = new JsonSerializerOptions();

                    jsonOptions.PropertyNameCaseInsensitive = true;

                    cart = JsonSerializer.Deserialize<CartResponseDto>(jsonResponse, jsonOptions);

                    
                    if(cart == null)
                    {
                        ViewBag.Error = "Cart details could not be loaded.";
                    }

                }
                else
                {
                    ViewBag.Error = "Cart details could not be loaded.";
                }
            }
            catch(HttpRequestException exception)
            {
                _logger.LogError(exception, "Error while requesting cart details.");

                ViewBag.Error = "Unable to connect to the Food Delivery API";
            }
            catch(JsonException exception)
            {
                _logger.LogError(exception, "Error while reading cart response");

                ViewBag.Error = "Unable to read cart details.";
            }

            return View(cart);
        }

        private string GetOrCreateCartId()
        {
            //1. Read the existing cookie
            string? protectedCartId = Request.Cookies[CartCookieName];

            //2. Check whether a cookie already exists
            if (!string.IsNullOrWhiteSpace(protectedCartId))
            {
                try
                {
                    //3. Read the protected cart id
                    string existingCartId = _protector.Unprotect(protectedCartId);

                    Guid parsedId;

                    //4. Verify the  cart id is valid
                    bool isValid = Guid.TryParseExact(existingCartId, "N", out parsedId);

                    if(isValid && parsedId != Guid.Empty)
                    {
                        return existingCartId;
                    }
                }
                catch(CryptographicException)
                {
                    //Invalid or modified cookie:
                    //generate a new Cart id below.
                }
            }
            //5. Generate a new Cart id

            string newCartId = Guid.NewGuid().ToString("N");

            // 6. Protect the cart id 
            string protectedValue = _protector.Protect(newCartId);

            //7. Cookie Settings

            CookieOptions cookieOptions = new CookieOptions();

            cookieOptions.HttpOnly = true;
            cookieOptions.Secure = true;
            cookieOptions.SameSite = SameSiteMode.Lax;
            cookieOptions.Expires = DateTimeOffset.UtcNow.AddDays(30);
            cookieOptions.Path = "/";
            cookieOptions.IsEssential = true;

            //8. Save the cookie in the browser
            Response.Cookies.Append(CartCookieName, protectedValue, cookieOptions);

            return newCartId;
        }
    }
}
