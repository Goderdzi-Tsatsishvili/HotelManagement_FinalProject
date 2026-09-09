
namespace HotelManagement.Application.Contracts.Service
{
    public interface IOtpService
    {
        Task<string> GenerateAndSaveOtpAsync(string userId, TimeSpan? expiration = null);
        Task<bool> ValidateOtpAsync(string userId, string inputOtp);
    }
}
