using System;
using System.Collections.Generic;

namespace FoodDelivery.Data.Entities;

public partial class CartHeader
{
    public int CartHeaderId { get; set; }

    public string CartId { get; set; } = null!;

    public int? UserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public virtual ICollection<CartDetail> CartDetails { get; set; } = new List<CartDetail>();

    public virtual User? User { get; set; }
}
