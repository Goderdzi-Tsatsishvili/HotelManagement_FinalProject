
using HotelManagement.Application.Models.Auth;
using HotelManagement.Application.Models.Guest;
using HotelManagement.Application.Models.Manager;

namespace HotelManagement.Application.Contracts.Service
{
    public interface IAuthService
    {
        Task<string> RegisterGuestAsync(RegistrationRequestDto request, string accountConfirmationUrl = null);
        Task<string> RegisterManagerAsync(int hotelId, RegistrationRequestDto request, string accountConfirmationUrl = null);
        Task<string> RegisterAdminAsync(RegistrationRequestDto request, string accountConfirmationUrl = null);
        Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
        Task LogoutAsync(string userId);
        Task<LoginResponseDto> RefreshTokenAsync(string refreshToken);
        Task RevokeRefreshTokenAsync(string refreshToken);
        Task ConfirmEmailAsync(string userId, string token);
        Task ResetPasswordAsync(string userId, string newPassword);
        Task<GuestForGettingDto> GetGuestByIdAsync(string guestId);
        Task<ManagerForGettingDto> GetManagerByIdAsync(string managerId);
        Task<int> DeleteManagerAsync(string managerId);
        Task<int> DeleteGuestAsync(string guestId);
    }
}
