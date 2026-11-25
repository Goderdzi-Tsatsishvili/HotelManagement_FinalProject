using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Reservation;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace HotelManagement.Application.Services
{
    public class ReservationService(IReservationRepository reservationRepo, IMapper mapper, IRoomService roomService, IReservationRoomRepository reservationRoomRepo) : IReservationService
    {
        public async Task<int> CreateReservationAsync(int hotelId, ReservationForCreatingDto model, string guestId)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");
            if (model is null) throw new BadRequestException("Request model cannot be null");
            if (model.CheckInDate < DateTime.UtcNow) throw new BadRequestException("Check-in date cannot be before today");
            if (model.CheckInDate >= model.CheckOutDate) throw new BadRequestException("Check-in date must be before check-out date");
            if (model.RoomId <= 0) throw new BadRequestException("RoomId cannot be less than or equal to 0");

            int result = 0;

            await reservationRepo.ExecuteInTransactionAsync(async () =>
            {
                var room = await roomService.GetRoomAsync(hotelId, model.RoomId);

                if (room is null) throw new NotFoundException($"Room with the Id {model.RoomId} not found");

                var conflictingReservations = await reservationRepo.GetAsync(
                    filter: rs =>
                    rs.ReservationRooms.Any(rr => rr.RoomId == model.RoomId) &&
                    rs.CheckInDate < model.CheckOutDate &&
                    rs.CheckOutDate > model.CheckInDate);

                if (conflictingReservations is not null) throw new NotAllowedException("The room is already reserved for the requested dates");

                var reservation = mapper.Map<Reservation>(model);

                if(reservation.CheckInDate > DateTime.UtcNow.Date)
                {
                    reservation.Status = "Upcoming";
                }
                else if(reservation.CheckInDate == DateTime.UtcNow.Date && reservation.CheckOutDate > DateTime.UtcNow.Date)
                {
                    reservation.Status = "Active";
                }
                else
                {
                    reservation.Status = "Completed";
                }

                reservation.GuestId = guestId;

                await reservationRepo.AddAsync(reservation);

                await reservationRepo.SaveAsync();

                var reservationRoom = new ReservationRoom
                {
                    RoomId = model.RoomId,
                    ReservationId = reservation.Id,
                };

                await reservationRoomRepo.AddAsync(reservationRoom);
                result = await reservationRoomRepo.SaveAsync();
            }, System.Data.IsolationLevel.Serializable);

            return result;
        }

        public async Task<ReservationForGettingDto> GetReservationAsync(int reservationId, string guestId)
        {
            if (reservationId <= 0) throw new BadRequestException("Reservation Id cannot be less than or equal to 0");

            var reservation = await reservationRepo.GetAsync(
                filter: rs => rs.Id == reservationId && rs.GuestId == guestId,
                include: rs => rs.Include(rs => rs.ReservationRooms));

            if (reservation is null) throw new NotFoundException($"Reservation with the Id {reservationId} not found");

            return mapper.Map<ReservationForGettingDto>(reservation);
        }

        public async Task<PagedResponseDto<ReservationListForGettingDto>> GetAllReservationsOfGuestAsync(string guestId, PagedRequestDto parameters)
        {
            var reservations = await reservationRepo.GetAllAsync(
                filter: rs => rs.GuestId == guestId,
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageSize: parameters.PageSize,
                pageNumber: parameters.PageNumber,
                includes: rs => rs.ReservationRooms);

            return MapToPagedResponse(reservations, parameters);
        }

        public async Task<PagedResponseDto<ReservationListForGettingDto>> GetReservationsOfHotelAsync(int hotelId, PagedRequestDto parameters)
        {
            if (hotelId <= 0) throw new BadRequestException("HotelId cannot be less than or equal to 0");

            var reservations = await reservationRepo.GetAllAsync(
                filter: rs => rs.ReservationRooms
                .Any(rr => rr.Room.HotelId == hotelId) ,
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageNumber: parameters.PageNumber,
                pageSize: parameters.PageSize);

            return MapToPagedResponse(reservations, parameters);
        }

        public async Task<PagedResponseDto<ReservationListForGettingDto>> GetReservationsBySearchParamsAsync(
            PagedRequestDto parameters,
            string guestId,
            ReservationForGettingBySearchDto searchParams)
        {
            var now = DateTime.UtcNow;

            var reservations = await reservationRepo.GetAllAsync(
                filter: rs =>
                    (!searchParams.HotelId.HasValue ||
                        rs.ReservationRooms.Any(rr => rr.Room.HotelId == searchParams.HotelId.Value)) &&
                    (rs.GuestId == guestId) &&
                    (!searchParams.RoomId.HasValue ||
                        rs.ReservationRooms.Any(rr => rr.RoomId == searchParams.RoomId.Value)) &&
                    (string.IsNullOrWhiteSpace(searchParams.Status)||
                        (searchParams.Status.Trim().ToLower() == "upcoming" && rs.CheckInDate > now) ||
                        (searchParams.Status.Trim().ToLower() == "active" && rs.CheckInDate <= now && rs.CheckOutDate > now) ||
                        searchParams.Status.Trim().ToLower() == "completed" && rs.CheckOutDate <= now) &&
                    (!searchParams.Date.HasValue ||
                        (rs.CheckInDate <= searchParams.Date.Value &&
                        rs.CheckOutDate > searchParams.Date.Value)),
                orderBy: BuildOrderBy(parameters.SortBy),
                ascending: parameters.Ascending,
                pageSize: parameters.PageSize,
                pageNumber: parameters.PageNumber);

            return MapToPagedResponse(reservations, parameters);
        }

        public async Task<bool> HasActiveOrUpcomingReservations(string guestId)
        {
            if (guestId is null) throw new BadRequestException("GuestId cannot be null");

            return await reservationRepo.ExistsAsync(r =>
                r.GuestId == guestId &&
                r.CheckOutDate > DateTime.UtcNow);
        }

        public async Task<int> UpdateReservationAsync(int reservationId, ReservationForUpdatingDto model, string guestId)
        {
            if (reservationId <= 0) throw new BadRequestException("ReservationId cannot be less than or equal to 0");
            if (model is null) throw new BadRequestException("Request model cannot be null");

            int result = 0;

            ValidateStayDates(model.CheckInDate, model.CheckOutDate);

            await reservationRepo.ExecuteInTransactionAsync(async () =>
            {
                var reservation = await reservationRepo.GetAsync(
                        filter: rs => rs.Id == reservationId && rs.GuestId == guestId,
                        include: rs => rs.Include(rs => rs.ReservationRooms));

                if (reservation is null) throw new NotFoundException($"Reservation with the Id {reservationId} not found");

                bool hasOverlap = await reservationRepo.ExistsAsync(rs =>
                    rs.Id != reservationId &&
                    rs.ReservationRooms.Any(rr => rr.RoomId == reservation.ReservationRooms.First().RoomId) &&
                    rs.CheckInDate < model.CheckOutDate &&
                    model.CheckInDate < rs.CheckOutDate);

                if (hasOverlap)
                {
                    throw new BadRequestException("The selected dates overlap with an existing reservation for this room.");
                }

                if (reservation.CheckInDate > DateTime.UtcNow.Date)
                {
                    reservation.Status = "Upcoming";
                }
                else if (reservation.CheckInDate == DateTime.UtcNow.Date && reservation.CheckOutDate > DateTime.UtcNow.Date)
                {
                    reservation.Status = "Active";
                }
                else
                {
                    reservation.Status = "Completed";
                }

                mapper.Map(model, reservation);
                reservationRepo.Update(reservation);
                result = await reservationRepo.SaveAsync();
            }, System.Data.IsolationLevel.Serializable);

            return result;
        }

        public async Task<int> DeleteReservationAsync(int reservationId, string guestId)
        {
            if (reservationId <= 0) throw new BadRequestException("ReservationId cannot be less than or equal to 0");

            var reservation = await reservationRepo.GetAsync(
                filter: rs => rs.Id == reservationId && rs.GuestId == guestId);

            if (reservation is null) throw new NotFoundException($"Reservation with the Id {reservationId} not found");

            reservationRepo.Remove(reservation);
            return await reservationRepo.SaveAsync();
        }

        //Private Helpers
        private void ValidateStayDates(DateTime checkIn, DateTime checkOut)
        {
            if (checkIn >= checkOut)
            {
                throw new BadRequestException("Check-out date must be later than the check-in date.");
            }

            if (checkIn.Date < DateTime.UtcNow.Date)
            {
                throw new BadRequestException("Check-in date cannot be in the past.");
            }
        }

        private static Expression<Func<Reservation, object>> BuildOrderBy(string sortBy)
        {
            return sortBy?.ToLower() switch
            {
                "checkin" => rs => rs.CheckInDate,
                "checkout" => rs => rs.CheckOutDate,
                _ => r => r.Id
            };
        }

        private PagedResponseDto<ReservationListForGettingDto> MapToPagedResponse(
            (IEnumerable<Reservation> Items, int TotalCount) reservations,
            PagedRequestDto parameters)
        {
            return new PagedResponseDto<ReservationListForGettingDto>
            {
                Items = reservations.Items.Any()
                    ? mapper.Map<IEnumerable<ReservationListForGettingDto>>(reservations.Items)
                    : Enumerable.Empty<ReservationListForGettingDto>(),
                TotalCount = reservations.TotalCount,
                PageNumber = parameters.PageNumber,
                PageSize = parameters.PageSize
            };
        }
    }
}
