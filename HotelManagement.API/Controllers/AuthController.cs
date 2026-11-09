using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Models.Auth;
using Microsoft.AspNetCore.Authorization;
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
            var res = await authService.RegisterAdminAsync(request);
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
            var res = await authService.RegisterGuestAsync(request);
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
        [HttpPost("{hotelId}/add-manager")]
        public async Task<IActionResult> RegisterManager([FromRoute] int hotelId, [FromBody] RegistrationRequestDto request)
        {
            var res = await authService.RegisterManagerAsync(hotelId, request);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("login")]
        public async Task<IActionResult> LoginUser([FromBody] LoginRequestDto request)
        {
            var res = await authService.LoginAsync(request);

            SetRefreshTokenCookie(res.RefreshToken);

            var resp = new CommonResponse()
            {
                Message = "User Logged-in Successfully",
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res.AccessToken
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> LogoutUser()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            await authService.LogoutAsync(userId);

            if (Request.Cookies.TryGetValue("refreshToken", out string? refreshToken))
            {
                await authService.RevokeRefreshTokenAsync(refreshToken);
            }

            Response.Cookies.Delete("refreshToken", new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/auth"
            });

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken([FromBody] string refreshToken)
        {
            var res = await authService.RefreshTokenAsync(refreshToken);

            SetRefreshTokenCookie(res.RefreshToken);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res.AccessToken
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("revoke-token")]
        public async Task<IActionResult> RevokeToken([FromBody] string refreshToken)
        {
            await authService.RevokeRefreshTokenAsync(refreshToken);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("confirm-email")]
        public async Task<IActionResult> ConfirmEmail([FromBody] EmailConfirmationDto model)
        {
            await authService.ConfirmEmailAsync(model);
            var resp = new CommonResponse()
            {
                Message = "Email Confirmed Successfully",
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpGet("me")]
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
        [HttpGet("get-manager/{managerId}")]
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
        [HttpDelete("guests/{guestId}/delete-guest")]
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

        [HttpPost("forgot-password")]
        public async Task<IActionResult> PasswordResetRequest([FromBody] string email)
        {
            await authService.PasswordResetRequestAsync(email);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] PasswordResetDto model)
        {
            await authService.ResetPasswordAsync(model);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        //Private Helper
        private void SetRefreshTokenCookie(string refreshToken)
        {
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Expires = DateTimeOffset.UtcNow.AddDays(10),
                Path = "/api/auth"
            };

            Response.Cookies.Append("refreshToken", refreshToken, cookieOptions);
        }
    }
}
