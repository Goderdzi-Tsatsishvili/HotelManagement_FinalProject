using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Review;

namespace HotelManagement.Application.Contracts.Service
{
    public interface IReviewService
    {
        Task<int> CreateReviewAsync(string guestId, int hotelId, ReviewForCreatingDto model);
        Task<ReviewForGettingDto> GetReviewAsync(string guestId, int reviewId);
        Task<PagedResponseDto<ReviewListForGettingDto>> GetReviewsAsync(string guestId, PagedRequestDto requestParams);
        Task<int> UpdateReviewAsync(string guestId, int reviewId, ReviewForUpdatingDto model);
        Task<int> DeleteReviewAsync(string guestId, int reviewId);
    }
}
