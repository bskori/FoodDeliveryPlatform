using FoodDelivery.API.Services;
using FoodDelivery.Data;
using FoodDelivery.Data.Entities;
using FoodDelivery.Models.Requests;
using FoodDelivery.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.IdentityModel.Tokens.Jwt;

namespace FoodDelivery.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<User> _passwordHasher;
        private readonly JwtTokenService _jwtTokenService;
        private readonly RefreshTokenService _refreshTokenService;

        public AuthController(AppDbContext context, IPasswordHasher<User> passwordHasher, JwtTokenService jwtTokenService, RefreshTokenService refreshTokenService)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _jwtTokenService = jwtTokenService;
            _refreshTokenService = refreshTokenService;
        }

        [HttpPost("register")]
        [AllowAnonymous]
        public async Task<IActionResult> Register(RegisterRequestDto request)
        {
            // 1. Prepare email
            string email = request.Email.Trim();

            string normalizedEmail = email.ToUpperInvariant();

            // 2. Check whether email already exists
            User? existingUser = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);

            if(existingUser != null)
            {
                return Conflict(new
                {
                    Message = "An user with this email already exists."
                });
            }

            // 3. Create a new user object
            User newUser = new User();

            newUser.FullName = request.FullName.Trim();
            newUser.Email = request.Email;
            newUser.NormalizedEmail = normalizedEmail;

            // 4. Assign a default role
            newUser.Role = "Customer";

            newUser.IsActive = true;
            newUser.CreatedAt = DateTime.UtcNow;

            // 5. Hash the password 
            newUser.PasswordHash = _passwordHasher.HashPassword(newUser, request.Password);

            // 6. Save user to database
            _context.Users.Add(newUser);

            await _context.SaveChangesAsync();

            // 7. Prepare response
            RegisterResponseDto response = new RegisterResponseDto();

            response.Message = "Registration successfull.";
            response.UserId = newUser.UserId;
            response.FullName = newUser.FullName;
            response.Email = newUser.Email;
            response.Role = newUser.Role;

            // 8. Return response
            return Ok(response);
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequestDto loginRequest)
        {
            // 1. Prepare email for lookup
            string normalizedEmail = loginRequest.Email.Trim().ToUpperInvariant();

            // 2. Find user in sql server
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);

            // 3. Check whether the user exists
            if (user == null)
            {
                return Unauthorized(new
                {
                    Message = "Invalid email or password"
                });
            }

            // 4. Check whether account is active
            if (!user.IsActive)
            {
                return Unauthorized(new
                {
                    Message = "Invalid email or password."
                });
            }

            // 5. Verify the password
            PasswordVerificationResult passwordResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash , loginRequest.Password);

            if(passwordResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new
                {
                    Message = "Invalid email or password."
                });
            }

            // 6. Generate the token
            string token = _jwtTokenService.GenerateToken(user.UserId.ToString(), user.FullName, user.Role);

            JwtSecurityToken jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

            DateTime accessTokenExpiresAtUtc = jwt.ValidTo;

            // 7. Generate a random refresh token
            string refreshToken = _refreshTokenService.GenerateRefreshToken();

            // 8. Hash the refresh token
            string refreshTokenHash = _refreshTokenService.HashRefreshToken(refreshToken);

            // 9. Get current UTC
            DateTime utcNow = DateTime.UtcNow;

            // 10. Create a database record
            RefreshToken refreshTokenRecord = new RefreshToken();

            refreshTokenRecord.UserId = user.UserId;
            refreshTokenRecord.TokenHash = refreshTokenHash;
            refreshTokenRecord.CreatedAtUtc = utcNow;
            refreshTokenRecord.ExpiresAtUtc = utcNow.AddDays(7);
            refreshTokenRecord.RevokedAtUtc = null;

            // 11. Save the hashed token to SQL Server

            _context.RefreshTokens.Add(refreshTokenRecord);

            await _context.SaveChangesAsync();

            // 12. Return the token

            Response.Headers["Cache-Control"] = "no-store";

            return Ok(new
            {
                Message = "Login succesfull.",
                AccessToken = token,
                RefreshToken = refreshToken,
                TokenType = "Bearer",
                AccessTokenExpiresAtUtc = accessTokenExpiresAtUtc,

                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role
            });
        }

        [HttpPost("refresh")]
        [AllowAnonymous]
        public async Task<IActionResult> Refresh(RefreshTokenRequestDto request)
        {
            //1. Validate the refresh token

            if(string.IsNullOrWhiteSpace(request.RefreshToken) || request.RefreshToken.Length > 256)
            {
                return BadRequest(new
                {
                    Message = "Invalid refresh token request."
                });
            }

            // 2. Hash the incoming refresh token

            string tokenHash = _refreshTokenService.HashRefreshToken(request.RefreshToken);

            // 3. Search for the token hash in SQL server

            RefreshToken? existingToken = await _context.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(x => x.TokenHash == tokenHash);

            if(existingToken == null)
            {
                return Unauthorized(new
                {
                    Message = "Invalid or expired refresh token."
                });
            }

            // 4. Check expiration and revocation

            DateTime utcNow = DateTime.UtcNow;

            if(existingToken.RevokedAtUtc != null || existingToken.ExpiresAtUtc <= utcNow)
            {
                return Unauthorized(new
                {
                    Message = "Invalid or expired refresh token."
                });
            }

            // 5. Find the customer 

            User? user = await _context.Users.FirstOrDefaultAsync(x => x.UserId == existingToken.UserId);

            if(user == null || !user.IsActive)
            {
                return Unauthorized(new
                {
                    Message = "Invalid or expired refresh token."
                });
            }

            // 6. Generate new JWT

            string newAccessToken = _jwtTokenService.GenerateToken(user.UserId.ToString(), user.FullName, user.Role);

            JwtSecurityToken newJwt = new JwtSecurityTokenHandler().ReadJwtToken(newAccessToken);

            DateTime newAccessTokenExpiresAtUtc = newJwt.ValidTo;

            // 7. Generate new refresh token

            string newRefreshToken = _refreshTokenService.GenerateRefreshToken();

            string newTokenHash = _refreshTokenService.HashRefreshToken(newRefreshToken);

            // 8. Begin a database transaction

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // 9. Revoke the old token if still valid

            int updatedRows = await _context.RefreshTokens
                .Where(x =>
                x.RefreshTokenId == existingToken.RefreshTokenId &&
                x.RevokedAtUtc == null &&
                x.ExpiresAtUtc > utcNow)
                .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    x => x.RevokedAtUtc,
                    (DateTime?)utcNow));

            if(updatedRows != 1)
            {
                await transaction.RollbackAsync();

                return Unauthorized(new
                {
                    Message = "Invalid or expired refresh token."
                });
            }

            //10. Create a NEW token record
            RefreshToken newTokenRecord = new RefreshToken();

            newTokenRecord.UserId = user.UserId;
            newTokenRecord.TokenHash = newTokenHash;
            newTokenRecord.CreatedAtUtc = utcNow;
            newTokenRecord.ExpiresAtUtc = utcNow.AddDays(7);
            newTokenRecord.RevokedAtUtc = null;

            _context.RefreshTokens.Add(newTokenRecord);

            await _context.SaveChangesAsync();

            //11. Comit both database changes

            await transaction.CommitAsync();

            //12. Return the new token pair

            Response.Headers["Cache-Control"] = "no-store";

            return Ok(new
            {
                Message = "Token refreshed successfully.",
                AccessToken = newAccessToken,
                RefreshToken = newRefreshToken,
                TokenType = "Bearer",
                AccessTokenExpiresAtUtc = newAccessTokenExpiresAtUtc,

                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role
            });

        }
    }
}
