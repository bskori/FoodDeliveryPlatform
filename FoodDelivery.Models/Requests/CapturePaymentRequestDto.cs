using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace FoodDelivery.Models.Requests
{
    public class CapturePaymentRequestDto
    {
        [Required]
        public string PaymentId { get; set; } = string.Empty;

        [Required]
        public string RazorpayOrderId { get; set; } = string.Empty;
    }
}
