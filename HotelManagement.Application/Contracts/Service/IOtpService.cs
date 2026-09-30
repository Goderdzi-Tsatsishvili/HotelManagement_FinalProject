
namespace HotelManagement.Application.Contracts.Service
{
    public interface IOtpService
    {
        Task<string> GenerateAndSaveOtpAsync(string email, TimeSpan? expiration = null);
        Task<bool> ValidateOtpAsync(string email, string inputOtp);
    }
}
