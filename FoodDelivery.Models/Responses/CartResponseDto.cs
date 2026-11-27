using System;
using System.Collections.Generic;
using System.Text;

namespace FoodDelivery.Models.Responses
{
    public class CartResponseDto
    {
        public string CartId { get; set; } = string.Empty;
        public List<CartItemResponseDto> Items { get; set; } = new List<CartItemResponseDto>();
        public decimal TotalAmount { get; set; }
    }
}
