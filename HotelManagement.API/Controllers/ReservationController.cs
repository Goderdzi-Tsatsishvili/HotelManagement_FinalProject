using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Reservation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;

namespace HotelManagement.API.Controllers
{
    [ApiController]
    [Route("api/hotels")]
    public class ReservationController(IReservationService reservationService) : ControllerBase
    {
        [Authorize(Roles = "Guest")]
        [HttpPost("{hotelId}/reservations/create-reservation")]
        public async Task<IActionResult> CreateReservation([FromRoute] int hotelId, [FromBody] ReservationForCreatingDto model)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var newReservation = await reservationService.CreateReservationAsync(hotelId, model, guestId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.Created),
                Result = newReservation
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest")]
        [HttpGet("reservations/{reservationId}")]
        public async Task<IActionResult> GetReservation([FromRoute] int reservationId)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var reservation = await reservationService.GetReservationAsync(reservationId, guestId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservation
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Manager, Admin")]
        [HttpGet("{hotelId}/reservations/get-all-of-hotel")]
        public async Task<IActionResult> GetReservationsOfHotel([FromRoute] int hotelId, [FromQuery] PagedRequestDto parameters)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var reservations = await reservationService.GetReservationsOfHotelAsync(hotelId, parameters, guestId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservations
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest")]
        [HttpGet("reservations/search")]
        public async Task<IActionResult> GetReservationsBySearch(
            [FromQuery] PagedRequestDto parameters,
            [FromQuery] ReservationForGettingBySearchDto searchParams)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var reservations = await reservationService.GetReservationsBySearchParamsAsync(parameters, guestId, searchParams);

            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservations
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest")]
        [HttpGet("reservations/get-all-of-guest")]
        public async Task<IActionResult> GetAllReservationsOfGuest([FromQuery] PagedRequestDto parameters)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var reservations = await reservationService.GetAllReservationsOfGuestAsync(guestId, parameters);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = reservations
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest")]
        [HttpPatch("reservations/{reservationId}/update")]
        public async Task<IActionResult> UpdateReservation([FromRoute] int reservationId, [FromBody] ReservationForUpdatingDto model)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var res = await reservationService.UpdateReservationAsync(reservationId, model, guestId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                IsSuccess = true,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                Result = res
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest")]
        [HttpDelete("reservations/{reservationId}/delete")]
        public async Task<IActionResult> DeleteReservation([FromRoute] int reservationId)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var res = await reservationService.DeleteReservationAsync(reservationId, guestId);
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
