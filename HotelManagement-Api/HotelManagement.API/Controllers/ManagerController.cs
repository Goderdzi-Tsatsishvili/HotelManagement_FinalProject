using HotelManagement.Application.Contracts.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace HotelManagement.API.Controllers
{
    [ApiController]
    [Route("api/hotels")]
    public class ManagerController(IAuthService authService) : ControllerBase
    {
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
    }
}
