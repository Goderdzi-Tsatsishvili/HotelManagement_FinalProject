using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Review;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Claims;

namespace HotelManagement.API.Controllers
{
    [ApiController]
    [Route("api/hotels")]
    public class ReviewController(IReviewService reviewService) : ControllerBase
    {
        [Authorize(Roles = "Guest")]
        [HttpPost("reviews/{hotelId}/create-review")]
        public async Task<IActionResult> CreateReview([FromRoute] int hotelId, [FromBody] ReviewForCreatingDto model)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var newReview = await reviewService.CreateReviewAsync(guestId, hotelId, model);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.Created),
                IsSuccess = true,
                Result = newReview
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest, Admin")]
        [HttpGet("reviews/{reviewId}")]
        public async Task<IActionResult> GetReview([FromRoute] int reviewId)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var review = await reviewService.GetReviewAsync(guestId, reviewId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                IsSuccess = true,
                Result = review
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest, Admin")]
        [HttpGet("reviews/get-all")]
        public async Task<IActionResult> GetAllReviewsOfGuest([FromQuery] PagedRequestDto parameters)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var reviews = await reviewService.GetReviewsAsync(guestId, parameters);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                IsSuccess = true,
                Result = reviews
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest")]
        [HttpPatch("reviews/{reviewId}/update-review")]
        public async Task<IActionResult> UpdateReview([FromRoute] int reviewId, [FromBody] ReviewForUpdatingDto model)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var updatedReview = await reviewService.UpdateReviewAsync(guestId, reviewId, model);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                IsSuccess = true,
                Result = updatedReview
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }

        [Authorize(Roles = "Guest")]
        [HttpDelete("reviews/{reviewId}/delete-review")]
        public async Task<IActionResult> DeleteReview([FromRoute] int reviewId)
        {
            var guestId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var deletedReview = await reviewService.DeleteReviewAsync(guestId, reviewId);
            var resp = new CommonResponse()
            {
                Message = CommonResponseMessage.SuccessMessage,
                HttpStatusCode = Convert.ToInt32(HttpStatusCode.OK),
                IsSuccess = true,
                Result = deletedReview
            };

            return StatusCode(resp.HttpStatusCode, resp);
        }
    }
}
