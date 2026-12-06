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
        public async Task<IActionResult> AddItem(int itemId, int quantity = 1)
        {
            // 1. Validate item and quantity
            if (itemId <= 0 || quantity <= 0 || quantity > 99)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid food item or quantity."
                });
            }

            // 2. Get customer's Cart ID
            string cartId = GetOrCreateCartId();

            // 3. Prepare request
            AddCartItemRequestDto request =
                new AddCartItemRequestDto();

            request.CartId = cartId;
            request.ItemId = itemId;
            request.Quantity = quantity;

            try
            {
                // 4. Create API client
                HttpClient client =
                    _httpClientFactory.CreateClient("FoodDeliveryAPI");

                // 5. Send request to API
                HttpResponseMessage response =
                    await client.PostAsJsonAsync("api/cart/items", request);

                // 6. Handle API errors
                if (!response.IsSuccessStatusCode)
                {
                    string errorResponse =
                        await response.Content.ReadAsStringAsync();

                    _logger.LogWarning(
                        "Add to cart failed. Status: {StatusCode}, Response: {Response}",
                        response.StatusCode,
                        errorResponse);

                    return StatusCode((int)response.StatusCode, new
                    {
                        success = false,
                        message = "Unable to add item to cart."
                    });
                }

                // 7. Read updated cart
                CartResponseDto? cartResponse =
                    await response.Content.ReadFromJsonAsync<CartResponseDto>();

                if (cartResponse == null)
                {
                    return StatusCode(502, new
                    {
                        success = false,
                        message = "Unable to read cart response."
                    });
                }

                // 8. Calculate total quantity
                int totalQuantity = 0;

                foreach (var item in cartResponse.Items)
                {
                    totalQuantity += item.Quantity;
                }

                // 9. Return JSON response
                return Ok(new
                {
                    success = true,
                    count = totalQuantity,
                    cart = cartResponse
                });
            }
            catch (HttpRequestException exception)
            {
                _logger.LogError(
                    exception,
                    "Error while adding food item to cart.");

                return StatusCode(503, new
                {
                    success = false,
                    message = "Unable to connect to Food Delivery API."
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateItem(int itemId, int quantity)
        {
            // 1. Validate request
            if (itemId <= 0 || quantity < 0 || quantity > 99)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid item or quantity."
                });
            }

            // 2. Get customer's Cart ID
            string cartId = GetOrCreateCartId();

            try
            {
                // 3. Create API client
                HttpClient client =
                    _httpClientFactory.CreateClient("FoodDeliveryAPI");

                HttpResponseMessage response;

                if (quantity == 0)
                {
                    // 4. Remove item when quantity reaches zero
                    response = await client.DeleteAsync(
                        $"api/cart/{cartId}/items/{itemId}");
                }
                else
                {
                    // 5. Prepare update request
                    UpdateCartItemRequestDto request =
                        new UpdateCartItemRequestDto();

                    request.CartId = cartId;
                    request.ItemId = itemId;
                    request.Quantity = quantity;

                    // 6. Update item quantity
                    response = await client.PutAsJsonAsync(
                        "api/cart/items", request);
                }

                // 7. Handle API errors
                if (!response.IsSuccessStatusCode)
                {
                    string errorResponse =
                        await response.Content.ReadAsStringAsync();

                    _logger.LogWarning(
                        "Cart update failed. Status: {StatusCode}, Response: {Response}",
                        response.StatusCode,
                        errorResponse);

                    return StatusCode((int)response.StatusCode, new
                    {
                        success = false,
                        message = "Unable to update your cart."
                    });
                }

                // 8. Read updated cart
                CartResponseDto? cartResponse =
                    await response.Content.ReadFromJsonAsync<CartResponseDto>();

                return Ok(new
                {
                    success = true,
                    cart = cartResponse
                });
            }
            catch (HttpRequestException exception)
            {
                _logger.LogError(
                    exception,
                    "Unable to update cart item.");

                return StatusCode(503, new
                {
                    success = false,
                    message = "Unable to connect to the Food Delivery API."
                });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetCartCount()
        {
            // 1. Get the customer's Cart ID
            string cartId = GetOrCreateCartId();

            try
            {
                // 2. Create API client
                HttpClient client =
                    _httpClientFactory.CreateClient("FoodDeliveryAPI");

                // 3. Request cart count
                HttpResponseMessage response =
                    await client.GetAsync($"api/cart/{cartId}/count");

                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(503, new { count = 0 });
                }

                // 4. Read API response
                string jsonResponse =
                    await response.Content.ReadAsStringAsync();

                using JsonDocument document =
                    JsonDocument.Parse(jsonResponse);

                int count = document.RootElement
                    .GetProperty("count")
                    .GetInt32();

                // 5. Return count to browser
                return Ok(new { count = count });
            }
            catch (HttpRequestException exception)
            {
                _logger.LogError(exception, "Unable to retrieve cart count.");

                return StatusCode(503, new { count = 0 });
            }
            catch (JsonException exception)
            {
                _logger.LogError(exception, "Unable to read cart count.");

                return StatusCode(500, new { count = 0 });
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
