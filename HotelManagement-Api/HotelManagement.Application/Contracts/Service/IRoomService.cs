
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Room;

namespace HotelManagement.Application.Contracts.Service
{
    public interface IRoomService
    {
        Task<int> CreateNewRoomAsync(int hotelId, RoomForCreatingDto model, string userId, bool isAdmin);
        Task<RoomForGettingDto> GetRoomAsync(int hotelId, int roomId);
        Task<PagedResponseDto<RoomListForGettingDto>> GetAllRoomsOfHotelAsync(int hotelId, PagedRequestDto parameters);
        Task<PagedResponseDto<RoomListForGettingDto>> GetAllRoomsAsync(PagedRequestDto parameters);
        Task<PagedResponseDto<RoomListForGettingDto>> GetRoomsByPriceAndAvailabilityAsync(int hotelId, PagedRequestDto parameters, RoomForGettingBySearchDto searchParams);
        Task<int> UpdateRoomAsync(int hoteId, int roomId, RoomForUpdatingDto model, List<int>? imageIds, string userId, bool isAdmin);
        Task<int> DeleteRoomAsync(int hotelId, int roomId, string userId, bool isAdmin);
    }
}
