
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Review;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using System.Linq.Expressions;

namespace HotelManagement.Application.Services
{
    public class ReviewService(IReviewRepo reviewRepo, IMapper mapper) : IReviewService
    {
        public async Task<int> CreateReviewAsync(string guestId, int hotelId, ReviewForCreatingDto model)
        {
            if (guestId is null) throw new BadRequestException("Guest ID is required.");
            if (hotelId <= 0) throw new BadRequestException("Hotel ID cannot be less than or equal to 0.");
            if (model is null || model.Rating < 0 || model.Rating > 5) throw new BadRequestException("Review data cannot be invalid.");

            var newReview = mapper.Map<Review>(model);
            newReview.GuestId = guestId;
            newReview.HotelId = hotelId;

            await reviewRepo.AddAsync(newReview);
            return await reviewRepo.SaveAsync();
        }

        public async Task<ReviewForGettingDto> GetReviewAsync(string guestId, int reviewId)
        {
            if (guestId is null) throw new BadRequestException("Guest ID is required.");
            if (reviewId <= 0) throw new BadRequestException("Review ID cannot be less than or equal to 0.");
            
            var review = await reviewRepo.GetAsync(
                rw => rw.Id == reviewId && rw.GuestId == guestId);

            if (review is null) throw new NotFoundException($"Review with the Id {reviewId} not found.");

            return mapper.Map<ReviewForGettingDto>(review);
        }

        public async Task<PagedResponseDto<ReviewListForGettingDto>> GetReviewsAsync(string guestId, PagedRequestDto parameters)
        {
            var reviews = await reviewRepo.GetAllAsync(
                filter: rw => rw.GuestId == guestId,
                orderBy: BuildOrderBy(parameters.SortBy),
                pageNumber: parameters.PageNumber,
                pageSize: parameters.PageSize,
                ascending: parameters.Ascending);

            return MapToPagedResponse(reviews, parameters);
        }

        public async Task<int> UpdateReviewAsync(string guestId, int reviewId, ReviewForUpdatingDto model)
        {
            if (guestId is null) throw new BadRequestException("Guest ID is required.");
            if (reviewId <= 0) throw new BadRequestException("Review ID cannot be less than or equal to 0.");
            if (model is null) throw new BadRequestException("Review data is required.");

            var existingReview = await reviewRepo.GetAsync(
                rw => rw.Id == reviewId && rw.GuestId == guestId);

            if (existingReview is null) throw new NotFoundException($"Review with the Id {reviewId} not found.");

            mapper.Map(model, existingReview);
            reviewRepo.Update(existingReview);
            return await reviewRepo.SaveAsync();
        }

        public async Task<int> DeleteReviewAsync(string guestId, int reviewId)
        {
            if (guestId is null) throw new BadRequestException("Guest ID is required.");
            if (reviewId <= 0) throw new BadRequestException("Review ID cannot be less than or equal to 0.");

            var existingReview = await reviewRepo.GetAsync(
                rw => rw.Id == reviewId && rw.GuestId == guestId);

            if (existingReview is null) throw new NotFoundException($"Review with the Id {reviewId} not found.");

            reviewRepo.Remove(existingReview);
            return await reviewRepo.SaveAsync();
        }

        //Private Helpers
        private static Expression<Func<Review, object>> BuildOrderBy(string sortBy)
        {
            return sortBy?.ToLower() switch
            {
                "rating" => rw => rw.Rating,
                _ => rw => rw.Id
            };
        }

        private PagedResponseDto<ReviewListForGettingDto> MapToPagedResponse((IEnumerable<Review> Items, int TotalCount) reviews, PagedRequestDto parameters)
        {
            return new PagedResponseDto<ReviewListForGettingDto>
            {
                Items = reviews.Items.Any()
                    ? mapper.Map<IEnumerable<ReviewListForGettingDto>>(reviews.Items)
                    : Enumerable.Empty<ReviewListForGettingDto>(),
                TotalCount = reviews.TotalCount,
                PageNumber = parameters.PageNumber,
                PageSize = parameters.PageSize
            };
        }
    }
}
