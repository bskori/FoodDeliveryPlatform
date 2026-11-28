using FoodDelivery.Models.Requests;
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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout()
        {
            // 1. Get the customer's Cart ID
            string cartId = GetOrCreateCartId();

            try
            {
                // 2. Create the API client
                HttpClient client = _httpClientFactory.CreateClient("FoodDeliveryAPI");

                // 3. Prepare the checkout request
                CheckoutRequestDto checkoutRequest = new CheckoutRequestDto();

                checkoutRequest.CartId = cartId;

                // 4. Send the request to checkout API
                HttpResponseMessage response = await client.PostAsJsonAsync("api/order/checkout", checkoutRequest);

                // 5. Check the API response
                if (!response.IsSuccessStatusCode)
                {
                    TempData["CheckoutError"] = "Unable to proceed with checkout. Please check your cart.";

                    return RedirectToAction("Index");
                }

                // 6. Read the checkout response
                CheckoutResponseDto? checkoutResponse = await response.Content.ReadFromJsonAsync<CheckoutResponseDto>();
                
                if(checkoutResponse == null)
                {
                    TempData["CheckoutError"] = "Unable to read checkout details.";

                    return RedirectToAction("Index");
                }

                return View("~/Views/Order/Checkout.cshtml", checkoutResponse);
            }
            catch(HttpRequestException exception)
            {
                _logger.LogError(exception, "Checkout API connection failed.");

                TempData["CheckoutError"] = "Unable to connect to the Food Delivery API.";

                return RedirectToAction("Index");
            }
            catch(JsonException exception)
            {
                _logger.LogError(exception, "Invalid checkout API respone.");

                TempData["CheckoutError"] = "Unable to read checkout details.";

                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePaymentOrder()
        {
            // 1. Get the customer's cart ID
            string cartId = GetOrCreateCartId();

            // 2. Prepare the payment order request
            CreatePaymentOrderRequestDto request = new CreatePaymentOrderRequestDto();

            request.CartId = cartId;

            try
            {
                // 3. Create the API client
                HttpClient client = _httpClientFactory.CreateClient("FoodDeliveryAPI");

                // 4. Send request to the API
                HttpResponseMessage response = await client.PostAsJsonAsync("api/order/create-payment-order", request);

                // 5. Read the API response 
                string jsonResponse = await response.Content.ReadAsStringAsync();

                // 6. Return the API response to javascript
                return new ContentResult
                {
                    Content = jsonResponse,
                    ContentType = "application/json",
                    StatusCode = (int)response.StatusCode
                };
            }
            catch(HttpRequestException exception)
            {
                _logger.LogError(exception, "Payment order API connection failed.");

                return StatusCode(503, new
                {
                    Message = "Unable connect to the payment service."
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CapturePayment([FromForm] CapturePaymentRequestDto request)
        {
            // 1. Validate the request 
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    Message = "Invalid payment details"
                });
            }

            try
            {
                // 2. Create the API client
                HttpClient client = _httpClientFactory.CreateClient("FoodDeliveryAPI");

                // 3. Send payment details to the API
                HttpResponseMessage response = await client.PostAsJsonAsync("api/order/capture-payment", request);

                // 4. Read the API response
                string responseJson = await response.Content.ReadAsStringAsync();

                // 5. Return the response to the browser
                return new ContentResult
                {
                    Content = responseJson,
                    ContentType = "application/json",
                    StatusCode = (int)response.StatusCode
                };
            }
            catch(HttpRequestException exception)
            {
                _logger.LogError(exception, "Payment capture API connection failed.");

                return StatusCode(503, new
                {
                    Message = "Unable to connect to the payment service."
                });
            }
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
