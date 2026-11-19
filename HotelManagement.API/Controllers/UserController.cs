using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Models.Cloudinary;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;

namespace HotelManagement.API.Controllers
{
    [ApiController]
    [Route("api/hotels")]
    public class UserController(IAuthService authService) : ControllerBase
    {
        [Authorize(Roles = "Guest, Manager, Admin")]
        [HttpGet("users/me")]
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

        [Authorize(Roles = "Guest, Manager, Admin")]
        [HttpPost("users/upload-photo")]
        public async Task<IActionResult> UploadPhoto([FromForm] CloudinaryUploadRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var res = await authService.UploadUserPhoto(userId, request);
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
        [HttpDelete("users/{guestId}/delete-guest")]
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
    }
}
