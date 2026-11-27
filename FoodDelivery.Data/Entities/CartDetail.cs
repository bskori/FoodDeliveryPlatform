using System;
using System.Collections.Generic;

namespace FoodDelivery.Data.Entities;

public partial class CartDetail
{
    public int CartDetailId { get; set; }

    public int CartHeaderId { get; set; }

    public int ItemId { get; set; }

    public int Quantity { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public virtual CartHeader CartHeader { get; set; } = null!;

    public virtual Item Item { get; set; } = null!;
}
