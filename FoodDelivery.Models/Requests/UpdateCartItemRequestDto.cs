using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace FoodDelivery.Models.Requests
{
    public class UpdateCartItemRequestDto
    {
        [Required]
        [StringLength(32, MinimumLength = 32)]
        public string CartId { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue)]
        public int ItemId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }
    }
}
