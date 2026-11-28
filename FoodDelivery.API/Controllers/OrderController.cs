using FoodDelivery.Data;
using FoodDelivery.Data.Entities;
using FoodDelivery.Models.Requests;
using FoodDelivery.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodDelivery.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OrderController : ControllerBase
    {
        private readonly AppDbContext _context;
        public OrderController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("checkout")]
        [AllowAnonymous]
        public async Task<IActionResult> Checkout(CheckoutRequestDto request)
        {
            // 1. Validate Cart ID
            if(!Guid.TryParseExact(request.CartId, "N", out Guid cartGuid))
            {
                return BadRequest(new
                {
                    Message = "Invalid Cart ID."
                });
            }

            string cartId = cartGuid.ToString("N");

            // 2. Find the customer's cart
            CartHeader? cartHeader = await _context.CartHeaders.FirstOrDefaultAsync(c => c.CartId == cartId);

            if(cartHeader == null)
            {
                return NotFound(new
                {
                    Message = "Cart not found."
                });
            }

            // 3. Retrieve cart items
            var cartItems = await
                (
                    from cartDetail in _context.CartDetails.AsNoTracking()
                    join item in _context.Items.AsNoTracking()
                    on cartDetail.ItemId equals item.ItemId
                    where cartDetail.CartHeaderId == cartHeader.CartHeaderId
                    select new
                    {
                        item.Price,
                        cartDetail.Quantity,
                        item.IsAvailable
                    }
                ).ToListAsync();

            // 4. Check whether the cart is empty
            if(cartItems.Count == 0)
            {
                return BadRequest(new
                {
                    Message = "Your cart is empty"
                });
            }

            // 5. Check item availability
            if(cartItems.Any(item => !item.IsAvailable))
            {
                return BadRequest(new
                {
                    Message = "Your cart contains unavailable items."
                });
            }

            // 6. Calcutale total quantity and total items
            int totalItems = 0;
            decimal totalAmount = 0;

            foreach(var item in cartItems)
            {
                totalItems += item.Quantity;
                totalAmount += item.Price;
            }

            // 7. Prepare checkout response
            CheckoutResponseDto response = new CheckoutResponseDto();

            response.CartId = cartId;
            response.TotalItems = totalItems;
            response.TotalAmount = totalAmount;
            response.Message = "Checkout details retrieved successfully.";

            return Ok(response);
        }
    }
}
