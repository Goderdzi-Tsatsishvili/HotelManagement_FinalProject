
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Reservation;

namespace HotelManagement.Application.Contracts.Service
{
    public interface IReservationService
    {
        Task<int> CreateReservationAsync(int hotelId, ReservationForCreatingDto model, string guestId);
        Task<ReservationForGettingDto> GetReservationAsync(int reservationId, string guestId);
        Task<PagedResponseDto<ReservationListForGettingDto>> GetAllReservationsOfGuestAsync(string guestId, PagedRequestDto parameters);
        Task<PagedResponseDto<ReservationListForGettingDto>> GetReservationsOfHotelAsync(int hotelId, PagedRequestDto parameters, string guestId);
        Task<PagedResponseDto<ReservationListForGettingDto>> GetReservationsBySearchParamsAsync(
            PagedRequestDto parameters,
            string guestId,
            ReservationForGettingBySearchDto searchParams);
        Task<bool> HasActiveOrUpcomingReservations(string guestId);
        Task<int> UpdateReservationAsync(int reservationId, ReservationForUpdatingDto model, string guestId);
        Task<int> DeleteReservationAsync(int reservationId, string guestId);
    }
}
