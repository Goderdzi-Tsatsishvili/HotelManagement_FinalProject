using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Reservation;
using HotelManagement.Application.Models.Room;
using HotelManagement.Application.Services;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Moq;
using System.Data;
using System.Linq.Expressions;

namespace HotelManagement.Test
{
    public class ReservationServiceTests
    {
        private readonly Mock<IReservationRepository> _reservationRepoMock;
        private readonly Mock<IReservationRoomRepository> _reservationRoomRepoMock;
        private readonly Mock<IRoomService> _roomServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly ReservationService _sut;

        public ReservationServiceTests()
        {
            _reservationRepoMock = new Mock<IReservationRepository>();
            _reservationRoomRepoMock = new Mock<IReservationRoomRepository>();
            _roomServiceMock = new Mock<IRoomService>();
            _mapperMock = new Mock<IMapper>();

            _reservationRepoMock.Setup(r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>(), It.IsAny<IsolationLevel>()))
                .Returns<Func<Task>, IsolationLevel>(async (action, isolationLevel) => await action());

            _sut = new ReservationService(
                _reservationRepoMock.Object,
                _mapperMock.Object,
                _roomServiceMock.Object,
                _reservationRoomRepoMock.Object);
        }

        //CreateReservationTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task CreateReservationAsync_WhenHotelIdInvalid_ThrowsBadRequestException(int invalidHotelId)
        {
            var model = new ReservationForCreatingDto { CheckInDate = DateTime.UtcNow, CheckOutDate = DateTime.UtcNow.AddDays(1), RoomId = 1 };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReservationAsync(invalidHotelId, model, "guest1"));
        }

        [Fact]
        public async Task CreateReservationAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReservationAsync(1, null, "guest1"));
        }

        [Fact]
        public async Task CreateReservationAsync_WhenCheckInAfterOrEqualsCheckOut_ThrowsBadRequestException()
        {
            var model = new ReservationForCreatingDto { CheckInDate = DateTime.UtcNow.AddDays(2), CheckOutDate = DateTime.UtcNow.AddDays(1), RoomId = 1 };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReservationAsync(1, model, "guest1"));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task CreateReservationAsync_WhenRoomIdInvalid_ThrowsBadRequestException(int invalidRoomId)
        {
            var model = new ReservationForCreatingDto { CheckInDate = DateTime.UtcNow, CheckOutDate = DateTime.UtcNow.AddDays(1), RoomId = invalidRoomId };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReservationAsync(1, model, "guest1"));
        }

        [Fact]
        public async Task CreateReservationAsync_WhenRoomNotFound_ThrowsNotFoundException()
        {
            var checkIn = DateTime.UtcNow.Date.AddDays(1);
            var model = new ReservationForCreatingDto
            {
                CheckInDate = checkIn,
                CheckOutDate = checkIn.AddDays(1),
                RoomId = 1
            };

            _roomServiceMock.Setup(s => s.GetRoomAsync(1, 1))
                .ReturnsAsync((RoomForGettingDto)null!);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.CreateReservationAsync(1, model, "guest1"));
        }

        [Fact]
        public async Task CreateReservationAsync_WhenRoomConflictingReservationExists_ThrowsNotAllowedException()
        {
            var checkIn = DateTime.UtcNow.Date.AddDays(1);
            var model = new ReservationForCreatingDto
            {
                CheckInDate = checkIn,
                CheckOutDate = checkIn.AddDays(1),
                RoomId = 1
            };
            var roomDto = new RoomForGettingDto { Id = 1 };

            _roomServiceMock.Setup(s => s.GetRoomAsync(1, 1)).ReturnsAsync(roomDto);
            _reservationRepoMock.Setup(r => r.GetAsync(
                            It.IsAny<Expression<Func<Reservation, bool>>>(),
                            It.IsAny<bool>(),
                            It.IsAny<CancellationToken>(),
                            It.Is<Func<IQueryable<Reservation>, IQueryable<Reservation>>>(x => true)))
                        .ReturnsAsync(new Reservation());

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.CreateReservationAsync(1, model, "guest1"));
        }

        [Fact]
        public async Task CreateReservationAsync_WhenValid_AddsAndSaves()
        {
            var checkIn = DateTime.UtcNow.Date.AddDays(1);
            var model = new ReservationForCreatingDto
            {
                CheckInDate = checkIn,
                CheckOutDate = checkIn.AddDays(1),
                RoomId = 1
            };
            var roomDto = new RoomForGettingDto { Id = 1 };
            var reservation = new Reservation { Id = 1 };

            _roomServiceMock.Setup(s => s.GetRoomAsync(1, 1)).ReturnsAsync(roomDto);
            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync((Reservation)null);

            _mapperMock.Setup(m => m.Map<Reservation>(model)).Returns(reservation);
            _reservationRepoMock.Setup(r => r.AddAsync(reservation)).Returns(Task.CompletedTask);
            _reservationRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
            _reservationRoomRepoMock.Setup(r => r.AddAsync(It.IsAny<ReservationRoom>())).Returns(Task.CompletedTask);
            _reservationRoomRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.CreateReservationAsync(1, model, "guest1");

            Assert.Equal(1, result);
            _reservationRepoMock.Verify(r => r.AddAsync(reservation), Times.Once);
            _reservationRoomRepoMock.Verify(r => r.AddAsync(It.IsAny<ReservationRoom>()), Times.Once);
        }

        //GetReservationTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetReservationAsync_WhenIdInvalid_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetReservationAsync(invalidId, "guest1"));
        }

        [Fact]
        public async Task GetReservationAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync((Reservation)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetReservationAsync(1, "guest1"));
        }

        [Fact]
        public async Task GetReservationAsync_WhenExists_ReturnsMappedDto()
        {
            var reservation = new Reservation { Id = 1, GuestId = "guest1" };
            var expectedDto = new ReservationForGettingDto { Id = 1 };

            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync(reservation);

            _mapperMock.Setup(m => m.Map<ReservationForGettingDto>(reservation)).Returns(expectedDto);

            var result = await _sut.GetReservationAsync(1, "guest1");

            Assert.NotNull(result);
            Assert.Equal(expectedDto.Id, result.Id);
        }

        //GetAllReservationsOfGuestTests

        [Fact]
        public async Task GetAllReservationsOfGuestAsync_WhenCalled_ReturnsPagedResponse()
        {
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var list = new List<Reservation> { new Reservation { Id = 1, GuestId = "guest1" } };
            var repoResult = (items: (IEnumerable<Reservation>)list, TotalCount: 1);

            _reservationRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Reservation, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Reservation, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetAllReservationsOfGuestAsync("guest1", parameters);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
        }

        //GetReservationsOfHotelTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetReservationsOfHotelAsync_WhenHotelIdInvalid_ThrowsBadRequestException(int invalidHotelId)
        {
            var parameters = new PagedRequestDto();
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetReservationsOfHotelAsync(invalidHotelId, parameters));
        }

        [Fact]
        public async Task GetReservationsOfHotelAsync_WhenValid_ReturnsPagedResponse()
        {
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var list = new List<Reservation> { new Reservation { Id = 1 } };
            var repoResult = (items: (IEnumerable<Reservation>)list, TotalCount: 1);

            _reservationRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Reservation, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Reservation, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetReservationsOfHotelAsync(1, parameters);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
        }

        //GetReservationsBySearchParamsTests

        [Fact]
        public async Task GetReservationsBySearchParamsAsync_WhenCalled_ReturnsPagedResponse()
        {
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var searchParams = new ReservationForGettingBySearchDto();
            var list = new List<Reservation> { new Reservation { Id = 1 } };
            var repoResult = (items: (IEnumerable<Reservation>)list, TotalCount: 1);

            _reservationRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Reservation, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Reservation, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetReservationsBySearchParamsAsync(parameters, "guest1", searchParams);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
        }

        //HasActiveOrUpcomingReservationsTests

        [Fact]
        public async Task HasActiveOrUpcomingReservations_WhenGuestIdIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.HasActiveOrUpcomingReservations(null));
        }

        [Fact]
        public async Task HasActiveOrUpcomingReservations_WhenExists_ReturnsTrue()
        {
            _reservationRepoMock.Setup(r => r.ExistsAsync(It.IsAny<Expression<Func<Reservation, bool>>>()))
                .ReturnsAsync(true);

            var result = await _sut.HasActiveOrUpcomingReservations("guest1");

            Assert.True(result);
        }

        //UpdateReservationTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task UpdateReservationAsync_WhenIdInvalid_ThrowsBadRequestException(int invalidId)
        {
            var model = new ReservationForUpdatingDto { CheckInDate = DateTime.UtcNow, CheckOutDate = DateTime.UtcNow.AddDays(1) };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateReservationAsync(invalidId, model, "guest1"));
        }

        [Fact]
        public async Task UpdateReservationAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateReservationAsync(1, null, "guest1"));
        }

        [Fact]
        public async Task UpdateReservationAsync_WhenNotFound_ThrowsNotFoundException()
        {
            var model = new ReservationForUpdatingDto { CheckInDate = DateTime.UtcNow, CheckOutDate = DateTime.UtcNow.AddDays(1) };

            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync((Reservation)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.UpdateReservationAsync(1, model, "guest1"));
        }

        [Fact]
        public async Task UpdateReservationAsync_WhenOverlapExists_ThrowsBadRequestException()
        {
            var model = new ReservationForUpdatingDto { CheckInDate = DateTime.UtcNow, CheckOutDate = DateTime.UtcNow.AddDays(1) };
            var reservation = new Reservation
            {
                Id = 1,
                ReservationRooms = new List<ReservationRoom> { new ReservationRoom { RoomId = 1 } }
            };

            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync(reservation);

            _reservationRepoMock.Setup(r => r.ExistsAsync(It.IsAny<Expression<Func<Reservation, bool>>>()))
                .ReturnsAsync(true);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateReservationAsync(1, model, "guest1"));
        }

        [Fact]
        public async Task UpdateReservationAsync_WhenValid_UpdatesAndSaves()
        {
            var model = new ReservationForUpdatingDto { CheckInDate = DateTime.UtcNow, CheckOutDate = DateTime.UtcNow.AddDays(1) };
            var reservation = new Reservation
            {
                Id = 1,
                ReservationRooms = new List<ReservationRoom> { new ReservationRoom { RoomId = 1 } }
            };

            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync(reservation);

            _reservationRepoMock.Setup(r => r.ExistsAsync(It.IsAny<Expression<Func<Reservation, bool>>>()))
                .ReturnsAsync(false);

            _reservationRepoMock.Setup(r => r.Update(reservation));
            _reservationRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.UpdateReservationAsync(1, model, "guest1");

            Assert.Equal(1, result);
            _reservationRepoMock.Verify(r => r.Update(reservation), Times.Once);
            _reservationRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        //DeleteReservationTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task DeleteReservationAsync_WhenIdInvalid_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteReservationAsync(invalidId, "guest1"));
        }

        [Fact]
        public async Task DeleteReservationAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync((Reservation)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteReservationAsync(1, "guest1"));
        }

        [Fact]
        public async Task DeleteReservationAsync_WhenValid_RemovesAndSaves()
        {
            var reservation = new Reservation { Id = 1, GuestId = "guest1" };

            _reservationRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Reservation, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Reservation>, IQueryable<Reservation>>>()))
                .ReturnsAsync(reservation);

            _reservationRepoMock.Setup(r => r.Remove(reservation));
            _reservationRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.DeleteReservationAsync(1, "guest1");

            Assert.Equal(1, result);
            _reservationRepoMock.Verify(r => r.Remove(reservation), Times.Once);
            _reservationRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}