using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace FoodDelivery.Models.Requests
{
    public class AddCartItemRequestDto
    {
        [Required]
        [StringLength(32, MinimumLength = 32)]
        public string CartId { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int ItemId { get; set; }

        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }
    }
}
