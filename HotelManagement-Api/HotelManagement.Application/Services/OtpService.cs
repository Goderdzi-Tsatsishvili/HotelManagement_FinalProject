
using HotelManagement.Application.Contracts.Service;
using Microsoft.Extensions.Caching.Distributed;
using System.Security.Cryptography;

namespace HotelManagement.Application.Services
{
    public class OtpService(IDistributedCache cache) : IOtpService
    {
        public async Task<string> GenerateAndSaveOtpAsync(string email, string purpose, TimeSpan? expiration = null)
        {
            var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

            var key = $"otp:{purpose}:{email}";
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiration ?? TimeSpan.FromMinutes(5)
            };

            await cache.SetStringAsync(key, otp, options);

            return otp;
        }

        public async Task<bool> ValidateOtpAsync(string email, string purpose, string inputOtp)
        {
            var key = $"otp:{purpose}:{email}";
            var storedOtp = await cache.GetStringAsync(key);

            if (storedOtp == null || storedOtp != inputOtp)
            {
                return false;
            }

            await cache.RemoveAsync(key);
            return true;
        }
    }
}
