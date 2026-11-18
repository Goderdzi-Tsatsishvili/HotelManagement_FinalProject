using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Hotel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;

namespace HotelManagement.API.Controllers
{
    [ApiController]
    [Route("api/hotels")]
    public class HotelController(IHotelService hotelService) : ControllerBase
    {
        [Authorize(Roles = "Admin")]
        [HttpPost("create-hotel")]
        public async Task<IActionResult> CreateNewHotel([FromForm] HotelForCreatingDto model)
        {
            var newHotel = await hotelService.CreateNewHotelAsync(model);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.Created),
                Result = newHotel
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpGet("get/{hotelId}")]
        public async Task<IActionResult> GetSingleHotel([FromRoute] int hotelId)
        {
            var hotel = await hotelService.GetHotelAsync(hotelId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = hotel
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpGet("get-all")]
        public async Task<IActionResult> GetAllHotels([FromQuery] PagedRequestDto model)
        {
            var hotels = await hotelService.GetAllHotelsAsync(model);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = hotels
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpGet("{hotelId}/get-with-manager")]
        public async Task<IActionResult> GetHotelWithManager([FromRoute] int hotelId)
        {
            var res = await hotelService.GetHotelWithManagerAsync(hotelId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [HttpGet("search")]
        public async Task<IActionResult> GetHotelsBySearch([FromQuery] HotelForGettingBySearchDto searchParams, [FromQuery] PagedRequestDto model)
        {
            var hotels = await hotelService.GetAllHotelsBySearchParamsAsync(searchParams, model);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = hotels
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles ="Manager, Admin")]
        [HttpPatch("update-hotel/{hotelId}")]
        public async Task<IActionResult> UpdateHotel([FromRoute] int hotelId, [FromForm] HotelForUpdatingDto model, [FromQuery] int? imageId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var isAdmin = User.IsInRole("Admin");

            var res = await hotelService.UpdateHotelAsync(hotelId, model, imageId, userId, isAdmin);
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
        [HttpDelete("delete-hotel/{hotelId}")]
        public async Task<IActionResult> DeleteHotel([FromRoute] int hotelId)
        {
            var result = await hotelService.DeleteHotelAsync(hotelId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = result
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }
    }
}
