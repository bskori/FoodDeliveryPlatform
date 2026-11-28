using FoodDelivery.Data.Entities;
using FoodDelivery.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;


namespace FoodDelivery.Data.Repositories.Implementations
{
    public class PaymentRepository:IPaymentRepository
    {
        private readonly AppDbContext _context;
        public PaymentRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Payment> AddAsync(Payment payment)
        {
            await _context.Payments.AddAsync(payment);
            await _context.SaveChangesAsync();

            return payment;
        }

        public async Task<Payment?> GetByRazorpayOrderIdAsync(string razorpayOrderId)
        {
            Payment? payment = await _context.Payments.FirstOrDefaultAsync(p => p.RazorpayOrderId == razorpayOrderId);
            return payment;
        }

        public async Task<Payment?> GetByRazorpayPaymentIdAsync(string razorpayPaymentId)
        {
            Payment? payment = await _context.Payments.FirstOrDefaultAsync(p => p.RazorpayPaymentId == razorpayPaymentId);
            return payment;
        }

        public async Task UpdateAsync(Payment payment)
        {
            _context.Payments.Update(payment);
            await _context.SaveChangesAsync();
        }
    }
}
