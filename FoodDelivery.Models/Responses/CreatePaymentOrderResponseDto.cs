using System;
using System.Collections.Generic;
using System.Text;

namespace FoodDelivery.Models.Responses
{
    public class CreatePaymentOrderResponseDto
    {
        public string RazorpayOrderId { get; set; } = string.Empty;
        public string RazorpayKeyId { get; set; } = string.Empty;
        public int Amount { get; set; }
        public string Currency { get; set; } = "INR";
    }
}
