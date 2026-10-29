using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;

namespace FoodDelivery.MVC.Controllers
{
    public class CartController : BaseController
    {
        private const string CartCookieName = "FoodDelivery.CartId";
        private readonly IDataProtector _protector;
        private readonly IWebHostEnvironment _environment;

        public CartController(IDataProtectionProvider dataProtectionProvider, IWebHostEnvironment environment)
        {
            _protector = dataProtectionProvider.CreateProtector("FoodDelivery.MVC.CartId.v1");
            _environment = environment;
        }

        [HttpGet]
        public IActionResult Index()
        {
            string cardId = GetOrCreateCartId();

            //Display the cart id only in development
            if (_environment.IsDevelopment())
            {
                ViewBag.CartId = cardId;
            }

            return View();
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
