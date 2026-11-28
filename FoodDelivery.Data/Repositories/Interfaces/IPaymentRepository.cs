using FoodDelivery.Data.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace FoodDelivery.Data.Repositories.Interfaces
{
    public interface IPaymentRepository
    {
        Task<Payment?> GetByRazorpayOrderIdAsync(string razorpayOrderId);
        Task<Payment?> GetByRazorpayPaymentIdAsync(string razorpayPaymentId);
        Task<Payment> AddAsync(Payment payment);
        Task UpdateAsync(Payment payment);
    }
}
