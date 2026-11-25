
using HotelManagement.Application.Models.Auth;
using HotelManagement.Application.Models.Guest;
using HotelManagement.Application.Models.Manager;
using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Contracts.Service
{
    public interface IAuthService
    {
        Task<string> RegisterGuestAsync(RegistrationRequestDto request);
        Task<string> RegisterManagerAsync(int hotelId, RegistrationRequestDto request);
        Task<string> RegisterAdminAsync(RegistrationRequestDto request);
        Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
        Task LogoutAsync(string userId);
        Task<LoginResponseDto> RefreshTokenAsync(string refreshToken);
        Task RevokeRefreshTokenAsync(string refreshToken);
        Task EmailConfirmationOtpRequestAsync(string userEmail);
        Task ConfirmEmailAsync(EmailConfirmationDto model);
        Task PasswordResetRequestAsync(string userEmail);
        Task ResetPasswordAsync(PasswordResetDto model);
        Task<GuestForGettingDto> GetGuestByIdAsync(string guestId);
        Task<int> UploadUserPhoto(string userId, IFormFile Image);
        Task<ManagerForGettingDto> GetManagerByIdAsync(string managerId);
        Task<int> DeleteManagerAsync(string managerId);
        Task<int> DeleteGuestAsync(string guestId);
    }
}
