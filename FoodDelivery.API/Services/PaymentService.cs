using FoodDelivery.API.Configuration;
using FoodDelivery.Data.Repositories.Interfaces;
using Microsoft.Extensions.Options;
using Razorpay.Api;
using RazorpayPayment = Razorpay.Api.Payment;
using PaymentEntity = FoodDelivery.Data.Entities.Payment;
using FoodDelivery.Data.Repositories.Implementations;

namespace FoodDelivery.API.Services
{
    public class PaymentService
    {
        private readonly RazorpayClient _razorpayClient;
        private readonly IPaymentRepository _paymentRepository;

        public string KeyId { get; private set; } = string.Empty;

        public PaymentService(IOptions<RazorpaySettings> options, IPaymentRepository paymentRepository) 
        {
            string keyId = options.Value.KeyId;
            string keySecret = options.Value.KeySecret;

            KeyId = keyId;

            _paymentRepository = paymentRepository;

            _razorpayClient = new RazorpayClient(
                keyId,
                keySecret
            );
        }

        //Create Razorpay Order and save payment record
        public async Task<string> CreateOrderAsync(decimal amount)
        {
            int amountInPaise = (int)(amount * 100);

            Dictionary<string, object> options = new Dictionary<string, object>();

            options.Add("amount", amountInPaise);
            options.Add("currency", "INR");
            options.Add("receipt", Guid.NewGuid().ToString());

            Razorpay.Api.Order order = _razorpayClient.Order.Create(options);

            string orderId = order["id"].ToString();

            // Save payment information in our database
            PaymentEntity paymentRecord = new PaymentEntity();

            paymentRecord.RazorpayOrderId = orderId;
            paymentRecord.Amount = amount;
            paymentRecord.Currency = "INR";
            paymentRecord.Status = "Created";
            paymentRecord.CreatedAtUtc = DateTime.UtcNow;
            paymentRecord.UpdatedAtUtc = DateTime.UtcNow;

            await _paymentRepository.AddAsync(paymentRecord);

            return orderId;
        }

        // Capture Razorpay payment and update database
        public async Task<Payment> CapturePaymentAsync(string paymentId, string razorpayOrderId) 
        {
            // 1. Fetch payment details from Razorpay
            RazorpayPayment payment = _razorpayClient.Payment.Fetch(paymentId);

            // 2. Verify that payment belongs to the supplied order
            string existingOrderId = payment["order_id"].ToString();

            if(existingOrderId != razorpayOrderId)
            {
                throw new InvalidOperationException("Payment does not belong to this Razorpay order.");
            }

            // 3. Find the payment record in our database
            PaymentEntity? paymentRecord = await _paymentRepository.GetByRazorpayOrderIdAsync(razorpayOrderId);

            if(paymentRecord == null)
            {
                throw new InvalidOperationException("Payment record was not found in the database");
            }

            // 4. Verify payment amount
            int razorpayAmount = Convert.ToInt32(payment["amount"]);

            int expectedAmount = (int)(paymentRecord.Amount * 100);

            if(razorpayAmount != expectedAmount)
            {
                throw new InvalidOperationException("Payment amount does not match the order amount.");
            }

            // 5. Check the payment status 
            string status = payment["status"].ToString();

            RazorpayPayment capturedPayment;

            if(status == "captured")
            {
                capturedPayment = payment;
            }
            else if(status == "authorized")
            {
                //Prepare capture request
                Dictionary<string, object> options = new Dictionary<string, object>();

                options.Add("amount", razorpayAmount);
                options.Add("currency", payment["currency"].ToString());

                //Capture payment
                capturedPayment = payment.Capture(options);
            }
            else
            {
                throw new InvalidOperationException("Payment is not authorized for capture.");
            }

            // 6. Update payment record in database 
            paymentRecord.RazorpayPaymentId = capturedPayment["id"].ToString();

            paymentRecord.Status = "Captured";

            paymentRecord.UpdatedAtUtc = DateTime.UtcNow;

            await _paymentRepository.UpdateAsync(paymentRecord);

            return capturedPayment;
        }
    }
}