using System.Security.Cryptography;
using System.Text;

namespace FoodDelivery.API.Services
{
    public class RefreshTokenService
    {
        public string GenerateRefreshToken()
        {
            // Generate 64 cryptographically secure random bytes
            byte[] randomBytes = RandomNumberGenerator.GetBytes(64);

            // Convert the bytes into string 
            string refreshToken = Convert.ToBase64String(randomBytes);

            return refreshToken;
        }

        public string HashRefreshToken(string refreshToken)
        {
            // Convert the token string into bytes
            byte[] tokenBytes = Encoding.UTF8.GetBytes(refreshToken);

            // Create a SHA-256 hash
            byte[] hashBytes = SHA256.HashData(tokenBytes);

            // Convert the hash into 64-character hex string
            string tokenHash = Convert.ToHexString(hashBytes);

            return tokenHash;

        }
    }
}
