using System;
using System.Collections.Generic;
using System.Text;

namespace FoodDelivery.Data.Entities
{
    public class Payment
    {
        public int PaymentId { get; set; }
        public string RazorpayOrderId { get; set; } = string.Empty;
        public string? RazorpayPaymentId { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "INR";
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }
}
