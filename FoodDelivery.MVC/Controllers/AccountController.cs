using FoodDelivery.Models.Requests;
using FoodDelivery.Models.Responses;
using FoodDelivery.MVC.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Json;

namespace FoodDelivery.MVC.Controllers
{
    public class AccountController : BaseController
    {
        private readonly ILogger<AccountController> _logger;
        private readonly IHttpClientFactory _httpClientFactory;
        public AccountController(ILogger<AccountController> logger, IHttpClientFactory httpClientFactory)
        {
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View(new RegisterViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel registerViewModel)
        {
            // 1. Check form validation
            if (!ModelState.IsValid)
            {
                return View(registerViewModel);
            }

            try
            {
                // 2. Create API client
                HttpClient client = _httpClientFactory.CreateClient("FoodDeliveryAPI");

                // 3. Prepare registration request
                RegisterRequestDto registerRequest = new RegisterRequestDto();

                registerRequest.FullName = registerViewModel.FullName;
                registerRequest.Email = registerViewModel.EmailAddress;
                registerRequest.Password = registerViewModel.Password;

                // 4. Send registration request to API
                HttpResponseMessage response = await client.PostAsJsonAsync("api/auth/register", registerRequest);

                // 5. Check API response
                if (response.IsSuccessStatusCode)
                {
                    TempData["SuccessMessage"] = "Registration successfull. Please login.";

                    return RedirectToAction("Login");
                }

                // 6. Handle registration failure
                string errorMessage = "Registration failed. Please try again.";

                if(response.StatusCode == System.Net.HttpStatusCode.Conflict)
                {
                    errorMessage = "An account with this email already exists.";
                }

                ModelState.AddModelError("", errorMessage);
            }
            catch(HttpRequestException exception)
            {
                _logger.LogError(exception, "Registration API connection failed.");

                ModelState.AddModelError("", "Unable to connect to the registration service.");
            }
            catch(System.Text.Json.JsonException exception)
            {
                _logger.LogError(exception, "Registration API returned invalid JSON.");

                ModelState.AddModelError("", "Unable to read the registration response.");
            }

            return View(registerViewModel);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login()
        {
            return View(new LoginRequestDto());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginRequestDto loginRequest)
        {
            if (!ModelState.IsValid)
            {
                return View(loginRequest);
            }

            try
            {   
                //Create our configured API
                HttpClient client = _httpClientFactory.CreateClient("FoodDeliveryAPI");

                //Send login details to the Web API
                HttpResponseMessage response = await client.PostAsJsonAsync("api/auth/login", loginRequest);

                //Check whether credentials were accepted
                if (!response.IsSuccessStatusCode)
                {
                    ModelState.AddModelError("", "Invalid email or password.");
                    return View(loginRequest);
                }

                //Convert the API Json into C# object
                LoginResponseDto? loginResponse = await response.Content.ReadFromJsonAsync<LoginResponseDto>();

                if(loginResponse == null || 
                    string.IsNullOrWhiteSpace(loginResponse.AccessToken) || 
                    string.IsNullOrWhiteSpace(loginResponse.RefreshToken) || 
                    loginResponse.AccessTokenExpiresAtUtc <= DateTimeOffset.UtcNow ||
                    loginResponse.UserId <= 0 || 
                    string.IsNullOrWhiteSpace(loginResponse.Email) || 
                    string.IsNullOrWhiteSpace(loginResponse.FullName) || 
                    string.IsNullOrWhiteSpace(loginResponse.Role) 
                    )
                {
                    ModelState.AddModelError("", "Login response was invalid.");

                    return View(loginRequest);
                }

                //Load the existing Session
                await HttpContext.Session.LoadAsync();

                //Store JWT on the MVC server in Session
                HttpContext.Session.SetString("AccessToken", loginResponse.AccessToken);

                //Store refresh token
                HttpContext.Session.SetString("RefreshToken", loginResponse.RefreshToken);

                //Store JWT expiration time
                HttpContext.Session.SetString("AccessTokenExpiresAtUtc", loginResponse.AccessTokenExpiresAtUtc.ToString("O"));

                //Create an MVC identity

                List<Claim> claims = new List<Claim>();

                //Customer database ID
                claims.Add(new Claim(ClaimTypes.NameIdentifier, loginResponse.UserId.ToString()));

                //Keep email as display name for our current layout
                claims.Add(new Claim(
                    ClaimTypes.Name,
                    loginResponse.Email.Trim()));

                //Customer email
                claims.Add(new Claim(
                    ClaimTypes.Email,
                    loginResponse.Email));

                //Customer role
                claims.Add(new Claim(
                    ClaimTypes.Role,
                    loginResponse.Role));

                //Customer full name
                claims.Add(new Claim(
                    "FullName",
                    loginResponse.FullName));

                ClaimsIdentity identity = new ClaimsIdentity(
                    claims,
                    CookieAuthenticationDefaults.AuthenticationScheme);

                ClaimsPrincipal claimsPrincipal = new ClaimsPrincipal(identity);


                //Create the authentication cookie
                AuthenticationProperties properties = new AuthenticationProperties();

                properties.IsPersistent = false;
                properties.ExpiresUtc = DateTime.UtcNow.AddHours(2);

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, claimsPrincipal, properties);

                // Redirect according to user role 
                if(string.Equals(loginResponse.Role, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Index", "Admin");
                }

                return RedirectToAction("Dashboard", "Account");
            }
            catch(HttpRequestException exception)
            {
                _logger.LogError(exception, "Login API connection failed");

                ModelState.AddModelError("", "Unable to connect to the login service.");
            }
            catch(JsonException exception)
            {
                _logger.LogError(exception, "Login API returned invalid JSON.");

                ModelState.AddModelError("", "Unable to read the login response.");
            }

            return View(loginRequest);
        }

        [Authorize]
        [HttpGet]
        public IActionResult Dashboard()
        {
            string? token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
            {
                return View("SessionExpired");
            }

            ViewBag.UserId = CurrentUserId;
            ViewBag.FullName = CurrentUserFullName;
            ViewBag.Email = CurrentUserEmail;
            ViewBag.Role = CurrentUserRole;

            return View();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            HttpContext.Session.Clear();

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Login");
        }


       

    }
}
