
namespace HotelManagement.Application.Contracts.Service
{
    public interface IOtpService
    {
        Task<string> GenerateAndSaveOtpAsync(string email, string purpose, TimeSpan? expiration = null);
        Task<bool> ValidateOtpAsync(string email, string purpose, string inputOtp);
    }
}
