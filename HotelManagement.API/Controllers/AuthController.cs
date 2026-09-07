using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Models.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;

namespace HotelManagement.API.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController(IAuthService authService) : ControllerBase
    {
        [Authorize(Roles = "Admin")]
        [HttpPost("register-admin")]
        public async Task<IActionResult> RegisterAdmin([FromBody] RegistrationRequestDto request)
        {
            var confirmationBaseUrl = BuildConfirmationBaseUrl(Request);
            var res = await authService.RegisterAdminAsync(request, confirmationBaseUrl);
            var resp = new CommonResponse()
            {
                Message = "Admin Registered Successfully",
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.Created),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("register")]
        public async Task<IActionResult> RegisterGuest([FromBody] RegistrationRequestDto request)
        {
            var confirmationBaseUrl = BuildConfirmationBaseUrl(Request);
            var res = await authService.RegisterGuestAsync(request, confirmationBaseUrl);
            var resp = new CommonResponse()
            {
                Message = "Guest Registered Successfully",
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.Created),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("{hotelId}/managers")]
        public async Task<IActionResult> RegisterManager([FromRoute] int hotelId, [FromBody] RegistrationRequestDto model)
        {
            var confirmationBaseUrl = BuildConfirmationBaseUrl(Request);
            var res = await authService.RegisterManagerAsync(hotelId, model, confirmationBaseUrl);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPatch("login")]
        public async Task<IActionResult> LoginUser([FromBody] LoginRequestDto request)
        {
            var res = await authService.LoginAsync(request);
            var resp = new CommonResponse()
            {
                Message = "User Logged-in Successfully",
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("Logout")]
        public async Task<IActionResult> LogoutUser()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            await authService.LogoutAsync(userId);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequestDto model)
        {
            var result = await authService.RefreshTokenAsync(model.RefreshToken);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = result
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("revoke-token")]
        public async Task<IActionResult> RevokeToken([FromBody] RefreshTokenRequestDto model)
        {
            await authService.RevokeRefreshTokenAsync(model.RefreshToken);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpGet("confirm-email")]
        public async Task<IActionResult> ConfirmEmail([FromQuery] string userId, [FromQuery] string token)
        {
            await authService.ConfirmEmailAsync(userId, token);
            var resp = new CommonResponse()
            {
                Message = "Email Confirmed Successfully",
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpGet("Me")]
        public async Task<IActionResult> GetUser()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var res = await authService.GetGuestByIdAsync(userId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet("Get-Manager/{managerId}")]
        public async Task<IActionResult> GetManagerById([FromRoute] string managerId)
        {
            var res = await authService.GetManagerByIdAsync(managerId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("guest/{guestId}/delete-guest")]
        public async Task<IActionResult> DeleteGuest([FromRoute] string guestId)
        {
            var res = await authService.DeleteGuestAsync(guestId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("managers/{managerId}/delete-manager")]
        public async Task<IActionResult> DeleteManager([FromRoute] string managerId)
        {
            var res = await authService.DeleteManagerAsync(managerId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] string newPassword)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            await authService.ResetPasswordAsync(userId, newPassword);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        //Private Helper
        private static string BuildConfirmationBaseUrl(HttpRequest request)
        {
            return $"{request.Scheme}://{request.Host}/api/auth/confirm-email";
        }
    }
}
