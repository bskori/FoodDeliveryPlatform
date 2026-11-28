using FoodDelivery.API.Services;
using FoodDelivery.Data;
using FoodDelivery.Data.Entities;
using FoodDelivery.Models.Requests;
using FoodDelivery.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Razorpay.Api;

namespace FoodDelivery.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OrderController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly PaymentService _paymentService;
        public OrderController(AppDbContext context, PaymentService paymentService)
        {
            _context = context;
            _paymentService = paymentService;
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
                totalAmount += item.Price * item.Quantity;
            }

            // 7. Prepare checkout response
            CheckoutResponseDto response = new CheckoutResponseDto();

            response.CartId = cartId;
            response.TotalItems = totalItems;
            response.TotalAmount = totalAmount;
            response.Message = "Checkout details retrieved successfully.";

            return Ok(response);
        }

        [HttpPost("create-payment-order")]
        [AllowAnonymous]
        public async Task<IActionResult> CreatePaymentOrder(CreatePaymentOrderRequestDto request)
        {
            // 1. Validate the Cart ID
            if(!Guid.TryParseExact(request.CartId, "N", out Guid cartGuid))
            {
                return BadRequest(new
                {
                    Message = "Invalid Cary ID."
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

            // 3. Retreive cart items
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

            // 4. Check whether cart is empty 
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
                    Message = "Your cart contains unavailable items"
                });
            }

            // 6. Calculate the actual cart amount
            decimal totalAmount = 0;

            foreach(var item in cartItems)
            {
                totalAmount += item.Price * item.Quantity;
            }

            if(totalAmount <= 0 || totalAmount * 100 > int.MaxValue)
            {
                return BadRequest(new
                {
                    Message = "Invalid payment amount."
                });
            }

            // 7. Create Razorpay order and save payment record
            string razorpayOrderId = await _paymentService.CreateOrderAsync(totalAmount);

            // 8. Prepare response
            CreatePaymentOrderResponseDto response = new CreatePaymentOrderResponseDto();

            response.RazorpayOrderId = razorpayOrderId;
            response.RazorpayKeyId = _paymentService.KeyId;
            response.Amount = (int)(totalAmount * 100);
            response.Currency = "INR";

            return Ok(response);
        }

        [HttpPost("capture-payment")]
        [AllowAnonymous]
        public async Task<IActionResult> CapturePayment(CapturePaymentRequestDto request)
        {
            // 1. Validate the request 
            if(string.IsNullOrWhiteSpace(request.PaymentId) || string.IsNullOrWhiteSpace(request.RazorpayOrderId))
            {
                return BadRequest(new
                {
                    Message = "Payment ID or Razorpay Order ID are required."
                });
            }

            try
            {
                // 2. Capture the payment and update database
                Razorpay.Api.Payment payment = await _paymentService.CapturePaymentAsync(request.PaymentId, request.RazorpayOrderId);

                // 3. Prepare response
                CapturePaymentResponseDto response = new CapturePaymentResponseDto();

                response.PaymentId = payment["id"].ToString();
                response.RazorpayOrderId = payment["order_id"].ToString();
                response.Status = payment["status"].ToString();
                response.Amount = Convert.ToInt32(payment["amount"]);
                response.Currency = payment["currency"].ToString();
                response.Message = "Payment captured successfully.";

                return Ok(response);
            }
            catch(InvalidOperationException exception)
            {
                return BadRequest(new
                {
                    Message = exception.Message
                });
            }
        }
    }
}
