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

        [Authorize(Roles = "Guest,Manager,Admin")]
        [HttpPost("logout")]
        public async Task<IActionResult> LogoutUser()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            await authService.LogoutAsync(userId);

            if (Request.Cookies.TryGetValue("refreshToken", out string refreshToken))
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

        [Authorize(Roles = "Guest,Manager,Admin")]
        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken()
        {
            var refreshToken = Request.Cookies["refreshToken"];

            if (string.IsNullOrEmpty(refreshToken))
            {
                var errorResp = new CommonResponse()
                {
                    Message = "Refresh token is missing",
                    IsSuccess = false,
                    HttpStatusCode = Convert.ToInt32(HttpStatusCode.BadRequest)
                };
                return StatusCode(errorResp.HttpStatusCode, errorResp);
            }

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
            if (string.IsNullOrEmpty(refreshToken))
            {
                var errorResp = new CommonResponse()
                {
                    Message = "Refresh token is missing",
                    IsSuccess = false,
                    HttpStatusCode = Convert.ToInt32(HttpStatusCode.BadRequest)
                };
                return StatusCode(errorResp.HttpStatusCode, errorResp);
            }

            await authService.RevokeRefreshTokenAsync(refreshToken);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK)
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpPost("request-email-confirm")]
        public async Task<IActionResult> RequestEmailConfirmation([FromBody] string email)
        {
            await authService.EmailConfirmationOtpRequestAsync(email);
            var resp = new CommonResponse()
            {
                Message = "Confirmation Code Requested Successfully",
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
                SameSite = SameSiteMode.None,
                Expires = DateTimeOffset.UtcNow.AddDays(10),
                Path = "/api/auth"
            };

            Response.Cookies.Append("refreshToken", refreshToken, cookieOptions);
        }
    }
}
