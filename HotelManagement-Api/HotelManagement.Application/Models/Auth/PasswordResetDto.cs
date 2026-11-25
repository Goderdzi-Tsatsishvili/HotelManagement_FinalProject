
namespace HotelManagement.Application.Models.Auth
{
    public class PasswordResetDto
    {
        public string Email { get; set; }
        public string NewPassword { get; set; }
        public string Otp { get; set; }
    }
}
