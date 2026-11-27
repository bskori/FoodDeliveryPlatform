using FoodDelivery.Data;
using FoodDelivery.Data.Entities;
using FoodDelivery.Models.Requests;
using FoodDelivery.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Razor.Hosting;
using Microsoft.AspNetCore.Server.HttpSys;
using Microsoft.EntityFrameworkCore;

namespace FoodDelivery.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CartController : ControllerBase
    {
        private readonly AppDbContext _context;
        public CartController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("items")]
        [AllowAnonymous]
        public async Task<IActionResult> AddItem(AddCartItemRequestDto request)
        {
            // 1. Validate Cart Id
            string normalizedCartId;

            if(!TryNormalizeCartId(request.CartId, out normalizedCartId))
            {
                return BadRequest(new
                {
                    Message = "Invalid Cart ID."
                });
            }

            // 2. Find the food item
            Item? item = await _context.Items.FirstOrDefaultAsync(x => x.ItemId == request.ItemId);

            if(item == null)
            {
                return NotFound(new
                {
                    Message = "Food item not found."
                });
            }

            // 3. Check the item availability
            if (!item.IsAvailable)
            {
                return Conflict(new
                {
                    Message = "This food item is currently unavailable."
                });
            }

            DateTime utcNow = DateTime.UtcNow;

            //4. Begin a database transaction 
            await using var transaction = await _context.Database.BeginTransactionAsync();

            //5. Find the customer's cart
            CartHeader? cartHeader = await _context.CartHeaders.FirstOrDefaultAsync(x => x.CartId == normalizedCartId);

            //6. Create a cart if it doesn't exist
            if(cartHeader == null)
            {
                cartHeader = new CartHeader();

                cartHeader.CartId = normalizedCartId;
                cartHeader.UserId = null;
                cartHeader.CreatedAtUtc = utcNow;
                cartHeader.UpdatedAtUtc = utcNow;

                _context.CartHeaders.Add(cartHeader);
                await _context.SaveChangesAsync();
            }

            // 7. Check whether the item already exists in the cart
            CartDetail? cartDetail = await _context.CartDetails.FirstOrDefaultAsync(x => x.CartHeaderId == cartHeader.CartHeaderId && x.ItemId == request.ItemId);
            
            if(cartDetail == null)
            {
                // 8 Add a new cart detail
                cartDetail = new CartDetail();

                cartDetail.CartHeaderId = cartHeader.CartHeaderId;

                cartDetail.ItemId = request.ItemId;
                cartDetail.Quantity = request.Quantity;
                cartDetail.CreatedAtUtc = utcNow;
                cartDetail.UpdatedAtUtc = utcNow;

                _context.CartDetails.Add(cartDetail);
            }
            else
            {
                // Prevent integer overflow
                if(cartDetail.Quantity > int.MaxValue - request.Quantity)
                {
                    return BadRequest(new
                    {
                        Message = "Requested quantity is too large."
                    });
                }

                // Increase the existing quantity
                cartDetail.Quantity += request.Quantity;

                cartDetail.UpdatedAtUtc = utcNow;
            }

            // 9. Update cart modification time
            cartHeader.UpdatedAtUtc = utcNow;

            // 10. Save changes

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            //11 . Return the updated cart

            CartResponseDto cartResponse = await BuildCartResponseAsync(cartHeader);

            return Ok(cartResponse);
        }

        [HttpPut("items")]
        [AllowAnonymous]
        public async Task<IActionResult> UpdateItem(UpdateCartItemRequestDto request)
        {
            // 1. Validate the cart id 
            if(!TryNormalizeCartId(request.CartId, out string cartId))
            {
                return BadRequest(new { message = "Invalid Cart ID." });
            }

            // 2. Find the cart header
            CartHeader? cartHeader = await _context.CartHeaders.FirstOrDefaultAsync(c => c.CartId == request.CartId);

            if(cartHeader == null)
            {
                return NotFound(new { message = "Cart not found." });
            }

            // 3. Find the requested item in the cart
            CartDetail? cartDetail = await _context.CartDetails.FirstOrDefaultAsync(c => c.CartHeaderId == cartHeader.CartHeaderId && c.ItemId == request.ItemId);

            if(cartDetail == null)
            {
                return NotFound(new { message = "Item not found in the cart." });
            }

            // 4. Update the quantity
            cartDetail.Quantity = request.Quantity;
            cartDetail.UpdatedAtUtc = DateTime.UtcNow;

            // 5. Save changes
            await _context.SaveChangesAsync();

            // 6. Return the updated cart
            CartResponseDto cartResponse = await BuildCartResponseAsync(cartHeader);

            return Ok(cartResponse);
        }

        [HttpDelete("{cartId}/items/{itemId}")]
        [AllowAnonymous]
        public async Task<IActionResult> RemoveItem(string cartId, int itemId)
        {
            // 1. Validate the cart id 
            if(!TryNormalizeCartId(cartId, out string normalizedCartId))
            {
                return BadRequest(new { message = "Invalid Cart ID." });
            }

            // 2. Find the cart header
            CartHeader? cartHeader = await _context.CartHeaders.FirstOrDefaultAsync(c => c.CartId == cartId);

            if(cartHeader == null)
            {
                return NotFound(new { message = "Cart not found." });
            }

            // 3. Find the item in the cart 
            CartDetail? cartDetail = await _context.CartDetails.FirstOrDefaultAsync(c => c.CartHeaderId == cartHeader.CartHeaderId
            && c.ItemId == itemId);

            if(cartDetail == null)
            {
                return NotFound(new { message = "Item not found in cart." });
            }

            // 4. Remove the item in the cart
            _context.CartDetails.Remove(cartDetail);

            // 5. Save changes
            await _context.SaveChangesAsync();

            // 6. Return updated cart
            CartResponseDto cartResponse = await BuildCartResponseAsync(cartHeader);

            return Ok(cartResponse);
        }

        [HttpGet("{cartId}/count")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCartCount(string cartId)
        {
            // 1. Validate the Cart Id.
            if(!TryNormalizeCartId(cartId, out string normalizedCartId))
            {
                return BadRequest(new { message = "Invalid cart Id." });
            }

            // 2. Find the Cart Header
            CartHeader? cartHeader = await _context.CartHeaders.FirstOrDefaultAsync(c => c.CartId == normalizedCartId);

            if(cartHeader == null)
            {
                return Ok(new { cartId = normalizedCartId, count = 0 });
            }

            // 3. Calculate the total quantity
            int count = await _context.CartDetails.Where(c => c.CartHeaderId == cartHeader.CartHeaderId)
                .SumAsync(c => (int?)c.Quantity) ?? 0;

            //  4. Return cart count
            return Ok(new
            {
                cartId = normalizedCartId,
                count = count
            });
        }

        [HttpGet("{cartId}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCart(string cartId)
        {
            // 1. Validate the cart ID
            string normalizedCartId;

            if (!TryNormalizeCartId(cartId, out normalizedCartId))
            {
                return BadRequest(new
                {
                    Message = "Invalid Cart ID."
                });
            }

            // 2. Find the cart
            CartHeader? cartHeader = await _context.CartHeaders.FirstOrDefaultAsync(x => x.CartId == normalizedCartId);

            // 3. Return an empty cart if none exists
            if(cartHeader == null)
            {
                CartResponseDto emptyCart = new CartResponseDto();

                emptyCart.CartId = normalizedCartId;

                return Ok(emptyCart);
            }

            // 4. Return the existing cart
            CartResponseDto cartResponse = await BuildCartResponseAsync(cartHeader);

            return Ok(cartResponse);
        }

        private async Task<CartResponseDto> BuildCartResponseAsync(CartHeader cartHeader)
        {
            // 1. Get cart details and thier food items

            List<CartItemResponseDto> cartItems =
                await
                (
                    from cartDetail in _context.CartDetails.AsNoTracking()

                    join item in _context.Items.AsNoTracking()
                        on cartDetail.ItemId equals item.ItemId

                    where cartDetail.CartHeaderId == cartHeader.CartHeaderId

                    orderby cartDetail.CartDetailId

                    select new CartItemResponseDto
                    {
                        CartDetailId = cartDetail.CartDetailId,

                        ItemId = cartDetail.ItemId,

                        Name = item.Name,

                        Price = item.Price,

                        Quantity = cartDetail.Quantity,

                        LineTotal = item.Price * cartDetail.Quantity,

                        IsAvailable = item.IsAvailable
                    }
                ).ToListAsync();

            // 2. Calculate the total amount 
            decimal totalAmount = 0;

            foreach(CartItemResponseDto cartItem in cartItems)
            {
                totalAmount += cartItem.LineTotal;
            }

            // 3. Prepare the respone
            CartResponseDto cartResponse = new CartResponseDto();

            cartResponse.CartId = cartHeader.CartId;
            cartResponse.Items = cartItems;
            cartResponse.TotalAmount = totalAmount;

            return cartResponse;

        }

        private static bool TryNormalizeCartId(string? cartId, out string normalizedCartId)
        {
            normalizedCartId = string.Empty;

            if(!Guid.TryParseExact(cartId, "N", out Guid parsedCartId))
            {
                return false;
            }

            if(parsedCartId == Guid.Empty)
            {
                return false;
            }

            normalizedCartId = parsedCartId.ToString("N");

            return true;
        }


    }


}
