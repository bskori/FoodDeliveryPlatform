using System;
using System.Collections.Generic;
using System.Text;

namespace FoodDelivery.Models.DTOs
{
    public class CategoryDto
    {
        public int CategoryId { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
