using System;
using System.Collections.Generic;
using System.Text;

namespace FoodDelivery.Models.Responses
{
    public class CapturePaymentResponseDto
    {
        public string PaymentId { get; set; } = string.Empty;
        public string RazorpayOrderId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int Amount { get; set; }
        public string Currency { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}
