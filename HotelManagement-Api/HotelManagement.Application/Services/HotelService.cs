
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Hotel;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace HotelManagement.Application.Services
{
    public class HotelService(IHotelRepository hotelRepo, IMapper mapper, ICloudinaryService cloudinaryService, IHotelImageRepo hotelImageRepo) : IHotelService
    {
        public async Task<int> CreateNewHotelAsync(HotelForCreatingDto model)
        {
            if (model is null)
                throw new BadRequestException("Creation Model cannot be empty");

            if (model.Rating < 0 || model.Rating > 5)
                throw new NotAllowedException("Hotel rating cannot be more than 5 or less than 0");

            var newHotel = mapper.Map<Hotel>(model);

            if (model.HotelImages is { Count: > 0 })
            {
                var uploadResults = await cloudinaryService.UploadHotelImagesAsync(model.HotelImages);

                foreach(var upload in uploadResults)
                {
                    var image = mapper.Map<HotelImage>(upload);
                    image.IsMain = model.IsMainHotelImage;

                    newHotel.HotelImages.Add(image);
                }
            }

            await hotelRepo.AddAsync(newHotel);
            return await hotelRepo.SaveAsync();
        }

        public async Task<HotelForGettingDto> GetHotelAsync(int hotelId)
        {
            if (hotelId <= 0)
                throw new BadRequestException("HotelId cannot be less or equal to 0");

            var hotel = await hotelRepo.GetAsync(
                filter: h => h.Id == hotelId,
                include: h => h
                    .Include(h => h.Managers)
                    .Include(h => h.HotelImages));

            if (hotel is null)
                throw new NotFoundException($"Hotel with the Id {hotelId} wasn't found");

            return mapper.Map<HotelForGettingDto>(hotel);
        }
        public async Task<PagedResponseDto<HotelListForGettingDto>> GetAllHotelsAsync(PagedRequestDto parameters)
        {
            var hotels = await hotelRepo.GetAllAsync(
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageNumber: parameters.PageNumber,
                pageSize: parameters.PageSize,
                includes: new Expression<Func<Hotel, object>>[]
                {
                    h => h.HotelImages,
                    h => h.Managers
                });

            return MapToPagedResponse(hotels, parameters);
        }

        public async Task<int> DeleteHotelAsync(int hotelId)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less or equal to 0");

            var hotel = await hotelRepo.GetAsync(
                filter: h => h.Id == hotelId,
                include: h => h
                    .Include(h => h.Rooms)
                        .ThenInclude(r => r.ReservationRooms)
                            .ThenInclude(rr => rr.Reservation));

            if (hotel is null) throw new NotFoundException($"Hotel With the Id {hotelId} not found");

            if (hotel.Rooms.Count != 0) throw new NotAllowedException("Hotel Deletion Not Allowed Because the Rooms arent Empty");
            if (hotel.Rooms
                .SelectMany(r => r.ReservationRooms)
                .Any(rr => rr.Reservation.CheckOutDate > DateTime.UtcNow))
                throw new NotAllowedException("Hotel Cannot have any active reservations");

            hotelRepo.Remove(hotel);
            return await hotelRepo.SaveAsync();
        }

        public async Task<HotelWithManagerForGettingDto> GetHotelWithManagerAsync(int? hotelId)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");

            var hotel = await hotelRepo.GetAsync(
                filter: h => h.Id == hotelId,
                include: h => h
                    .Include(h => h.Managers)
                    .Include(h => h.HotelImages));

            if (hotel is null) throw new NotFoundException($"Hotel with the Id {hotelId} not found");

            return mapper.Map<HotelWithManagerForGettingDto>(hotel);
        }

        public async Task<PagedResponseDto<HotelListForGettingDto>> GetAllHotelsBySearchParamsAsync(HotelForGettingBySearchDto searchParams, PagedRequestDto parameters)
        {
            var hotels = await hotelRepo.GetAllAsync(
                filter: h => 
                (searchParams.CountryName == null || h.Country.ToLower() == searchParams.CountryName.ToLower()) &&
                (searchParams.City == null || h.City.ToLower() == searchParams.City.ToLower()) &&
                (!searchParams.Rating.HasValue || h.Rating == searchParams.Rating),
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageNumber: parameters.PageNumber,
                pageSize: parameters.PageSize,
                includes: h => h.HotelImages);

            return MapToPagedResponse(hotels, parameters);
        }

        public async Task<int> UpdateHotelAsync(int hotelId, HotelForUpdatingDto model, List<int>? imageIds, string userId, bool isAdmin)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less or equal to 0");
            if (model is null) throw new BadRequestException("Request model cannot be null");
            if (model.Rating.HasValue && model.Rating < 0) throw new BadRequestException("Model rating annot be less than 0");

            var hotel = await hotelRepo.GetAsync(filter: h => h.Id == hotelId,
                                                 include: h => h.Include(h => h.Managers));

            if (hotel is null) throw new NotFoundException($"Hotel with the Id {hotelId} wasnt found'");


            if (!isAdmin && !hotel.Managers.Any(m => m.Id == userId)) throw new NotAllowedException("You are not allowed to modify this hotel");



            if (imageIds is { Count: > 0 })
            {
                var imageIdsToDelete = imageIds
                     .Where(id => id > 0)
                     .Distinct()
                     .ToList();

                foreach(var imageId in imageIdsToDelete)
                {
                    var image = await hotelImageRepo.GetAsync(filter: i => i.Id == imageId && i.HotelId == hotelId);
                    if (image is null) throw new NotFoundException($"Image with the Id {imageId} wasnt found for the hotel with the Id {hotelId}'");
                    await cloudinaryService.DeleteHotelImageAsync(image.Id);
                    hotelImageRepo.Remove(image);
                }
            }

            if(model.HotelImages != null)
            {
                var uploadResults = await cloudinaryService.UploadHotelImagesAsync(model.HotelImages);

                foreach(var upload in uploadResults)
                {
                    var image = mapper.Map<HotelImage>(upload);
                    image.IsMain = model.IsMainHotelImage;

                    hotel.HotelImages.Add(image);
                }
            }

            mapper.Map(model, hotel);
            hotelRepo.Update(hotel);
            return await hotelRepo.SaveAsync();
        }

        //Private Helpers
        private static Expression<Func<Hotel, object>> BuildOrderBy(string sortBy)
        {
            return sortBy?.ToLower() switch
            {
                "country" => h => h.Country,
                "city" => h => h.City,
                "rating" => h => h.Rating,
                "name" => h => h.Name,
                _ => h => h.Id
            };
        }

        private PagedResponseDto<HotelListForGettingDto> MapToPagedResponse((IEnumerable<Hotel> Items, int TotalCount) hotels, PagedRequestDto parameters)
        {
            return new PagedResponseDto<HotelListForGettingDto>
            {
                Items = hotels.Items.Any()
                    ? mapper.Map<IEnumerable<HotelListForGettingDto>>(hotels.Items)
                    : Enumerable.Empty<HotelListForGettingDto>(),
                TotalCount = hotels.TotalCount,
                PageNumber = parameters.PageNumber,
                PageSize = parameters.PageSize
            };
        }
    }
}
