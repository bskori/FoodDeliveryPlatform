using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace FoodDelivery.Models.Requests
{
    public class CheckoutRequestDto
    {
        [Required]
        public string CartId { get; set; } = string.Empty;
    }
}
