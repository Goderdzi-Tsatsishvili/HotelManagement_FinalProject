
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Room;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace HotelManagement.Application.Services
{
    public class RoomService(IRoomRepository roomRepo, IMapper mapper, IRoomImageRepo roomImageRepo, ICloudinaryService cloudinaryService, UserManager<AppUser> userManager) : IRoomService
    {
        public async Task<int> CreateNewRoomAsync(int hotelId, RoomForCreatingDto model, string userId, bool isAdmin)
        {
            if (model is null) throw new BadRequestException("Request model cannot be null");
            if (model.Price <= 0) throw new NotAllowedException("The room price cannot be less than or equal to 0");

            var user = await userManager.FindByIdAsync(userId);
            if(user is null) throw new BadRequestException($"User not found");

            if (!isAdmin && user.HotelId != hotelId) throw new NotAllowedException("You are not allowed to create a room for this hotel");

            var newRoom = mapper.Map<Room>(model);
            newRoom.HotelId = hotelId;

            if(model.RoomImages is { Count: > 0 })
            {
                var uploadResults = await cloudinaryService.UploadRoomImagesAsync(model.RoomImages);

                foreach(var upload in uploadResults)
                {
                    var image = mapper.Map<RoomImage>(upload);
                    image.IsMain = model.IsMainRoomImage;

                    newRoom.RoomImages.Add(image);
                }
            }

            await roomRepo.AddAsync(newRoom);
            return await roomRepo.SaveAsync();
        }

        public async Task<RoomForGettingDto> GetRoomAsync(int hotelId, int roomId)
        {
            if (roomId <= 0) throw new BadRequestException("Request Id cannot be less or equal to 0");

            var room = await roomRepo.GetAsync(
                filter: r => r.Id == roomId
                &&
                r.HotelId == hotelId,
                include: r => r
                    .Include(r => r.RoomImages));

            if (room is null) throw new NotFoundException($"Room with the Id {roomId} not found");
            return mapper.Map<RoomForGettingDto>(room);
        }

        public async Task<PagedResponseDto<RoomListForGettingDto>> GetAllRoomsOfHotelAsync(int hotelId, PagedRequestDto parameters)
        {
            var rooms = await roomRepo.GetAllAsync(
                filter: r => r.HotelId == hotelId,
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageNumber: parameters.PageNumber,
                pageSize: parameters.PageSize,
                includes: r => r.RoomImages);

            return MapToPagedResponse(rooms, parameters);
        }

        public async Task<PagedResponseDto<RoomListForGettingDto>> GetAllRoomsAsync(PagedRequestDto parameters)
        {
            var rooms = await roomRepo.GetAllAsync(
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageSize: parameters.PageSize,
                pageNumber: parameters.PageNumber,
                includes: r => r.RoomImages);

            return MapToPagedResponse(rooms, parameters);
        }

        public async Task<PagedResponseDto<RoomListForGettingDto>> GetRoomsByPriceAndAvailabilityAsync(int hotelId, PagedRequestDto parameters, RoomForGettingBySearchDto searchParams)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");
            if (searchParams.MinPrice <= 0) throw new BadRequestException("MinPrice cannot be less than or equal to 0");
            if (searchParams.MaxPrice <= 0) throw new BadRequestException("MaxPrice cannot be less than or eqaul to 0");

            var rooms = await roomRepo.GetAllAsync(
                filter: r => r.HotelId == hotelId &&
                             (!searchParams.MinPrice.HasValue || r.Price >= searchParams.MinPrice.Value) &&
                             (!searchParams.MaxPrice.HasValue || r.Price <= searchParams.MaxPrice.Value) &&
                             !r.ReservationRooms.Any(rr => rr.Reservation.CheckInDate <= searchParams.Date &&
                                                     rr.Reservation.CheckOutDate > searchParams.Date),
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageNumber: parameters.PageNumber,
                pageSize: parameters.PageSize,
                includes: r => r.RoomImages);

            return MapToPagedResponse(rooms, parameters);
        }

        public async Task<int> UpdateRoomAsync(int hotelId, int roomId, RoomForUpdatingDto model, List<int>? imageIds, string userId, bool isAdmin)
        {
            if (model is null) throw new BadRequestException("Request model cannot be null");
            if (roomId <= 0) throw new BadRequestException("Room Id cannot be less than or equal to 0");
            if (hotelId <= 0) throw new BadRequestException("Hotel Id cannot be less than or equal to 0");
            if (model.Price != null && model.Price <= 0) throw new NotAllowedException("The room price cannot be less than or equal to 0");

            var room = await roomRepo.GetAsync(
                filter: r => r.Id == roomId && r.HotelId == hotelId);

            if (room is null) throw new NotFoundException($"Room with the Id {roomId} not found");

            var user = await userManager.FindByIdAsync(userId);
            if (user is null) throw new BadRequestException("User not found");

            if(!isAdmin && user.HotelId != hotelId) throw new NotAllowedException("You are not allowed to update a room for this hotel");

            if (imageIds is { Count: > 0} )
            {
                var imageIdsToDelete = imageIds
                    .Where(id => id > 0)
                    .Distinct()
                    .ToList();
                foreach(var imageId in imageIdsToDelete)
                {
                    var image = await roomImageRepo.GetAsync(filter: ri => ri.Id == imageId && ri.RoomId == roomId);
                    if (image is null) throw new NotFoundException($"Room Image with the Id {imageId} not found");
                    await cloudinaryService.DeleteRoomImageAsync(image.Id);
                    roomImageRepo.Remove(image);
                }
            }

            if (model.RoomImages != null)
            {
                var uploadResults = await cloudinaryService.UploadRoomImagesAsync(model.RoomImages);

                foreach(var upload in uploadResults)
                {
                    var image = mapper.Map<RoomImage>(upload);
                    image.IsMain = model.IsMainRoomImage;

                    room.RoomImages.Add(image);
                }
            }

            mapper.Map(model, room);
            roomRepo.Update(room);
            return await roomRepo.SaveAsync();
        }

        public async Task<int> DeleteRoomAsync(int hotelId, int roomId, string userId, bool isAdmin)
        {
            if (hotelId <= 0) throw new BadRequestException("Hotel Id cannot be less than or equal to 0");
            if (roomId <= 0) throw new BadRequestException("Room Id cannot be less than or equal to 0");

            var room = await roomRepo.GetAsync(
                filter: r => r.Id == roomId && r.HotelId == hotelId,
                include: r => r
                .Include(r => r.ReservationRooms)
                    .ThenInclude(rr => rr.Reservation));

            var user = await userManager.FindByIdAsync(userId);
            if (user is null) throw new BadRequestException("User not found");

            if(!isAdmin && user.HotelId != hotelId) throw new NotAllowedException("You are not allowed to delete a room for this hotel");

            if (room is null) throw new NotFoundException($"Room with the Id {roomId} not found");
            if (room.ReservationRooms
                .Select(rs => rs.Reservation)
                .Any(rs => rs.CheckInDate <= DateTime.UtcNow && rs.CheckOutDate > DateTime.UtcNow))
                throw new NotAllowedException("Room cannot be deleted bacause it has an active reservation");
            if (room.ReservationRooms
                .Select(rs => rs.Reservation)
                .Any(rs => rs.CheckInDate > DateTime.UtcNow && rs.CheckOutDate > DateTime.UtcNow))
                throw new NotAllowedException("Room cannot be deleted because it has an upcoming reservation");

            roomRepo.Remove(room);
            return await roomRepo.SaveAsync();
        }

        //Private Helpers
        private static Expression<Func<Room, object>> BuildOrderBy(string sortBy)
        {
            return sortBy?.ToLower() switch
            {
                "name" => r => r.Name,
                "price" => r => r.Price,
                _ => r => r.Id
            };
        }

        private PagedResponseDto<RoomListForGettingDto> MapToPagedResponse(
            (IEnumerable<Room> Items, int TotalCount) rooms,
            PagedRequestDto parameters)
        {
            return new PagedResponseDto<RoomListForGettingDto>
            {
                Items = rooms.Items.Any()
                    ? mapper.Map<IEnumerable<RoomListForGettingDto>>(rooms.Items)
                    : Enumerable.Empty<RoomListForGettingDto>(),
                TotalCount = rooms.TotalCount,
                PageNumber = parameters.PageNumber,
                PageSize = parameters.PageSize
            };
        }
    }
}
