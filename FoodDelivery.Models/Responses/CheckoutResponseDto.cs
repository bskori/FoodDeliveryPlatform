using System;
using System.Collections.Generic;
using System.Text;

namespace FoodDelivery.Models.Responses
{
    public class CheckoutResponseDto
    {
        public string CartId { get; set; } = string.Empty;
        public int TotalItems { get; set; }
        public decimal TotalAmount { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
