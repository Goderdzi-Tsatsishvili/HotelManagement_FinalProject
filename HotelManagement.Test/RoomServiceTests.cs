
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Room;
using HotelManagement.Application.Services;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.AspNetCore.Identity;
using Moq;
using System.Linq.Expressions;

namespace HotelManagement.Test
{
    public class RoomServiceTests
    {
        private readonly Mock<IRoomRepository> _roomRepoMock;
        private readonly Mock<IRoomImageRepo> _roomImageRepoMock;
        private readonly Mock<ICloudinaryService> _cloudinaryServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly Mock<UserManager<AppUser>> _userManagerMock;
        private readonly RoomService _sut;

        public RoomServiceTests()
        {
            _roomRepoMock = new Mock<IRoomRepository>();
            _roomImageRepoMock = new Mock<IRoomImageRepo>();
            _cloudinaryServiceMock = new Mock<ICloudinaryService>();
            _mapperMock = new Mock<IMapper>();

            var userStoreMock = new Mock<IUserStore<AppUser>>();
            _userManagerMock = new Mock<UserManager<AppUser>>(userStoreMock.Object, null, null, null, null, null, null, null, null);

            _sut = new RoomService(
                _roomRepoMock.Object,
                _mapperMock.Object,
                _roomImageRepoMock.Object,
                _cloudinaryServiceMock.Object,
                _userManagerMock.Object);
        }

        //CreateNewRoomTests

        [Fact]
        public async Task CreateNewRoomAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateNewRoomAsync(1, null, "user1", false));
        }

        [Fact]
        public async Task CreateNewRoomAsync_WhenPriceIsLessOrEqualZero_ThrowsNotAllowedException()
        {
            var model = new RoomForCreatingDto { Price = 0 };
            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.CreateNewRoomAsync(1, model, "user1", false));
        }

        [Fact]
        public async Task CreateNewRoomAsync_WhenUserNotFound_ThrowsBadRequestException()
        {
            var model = new RoomForCreatingDto { Price = 100 };
            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateNewRoomAsync(1, model, "user1", false));
        }

        [Fact]
        public async Task CreateNewRoomAsync_WhenNotAdminAndHotelMismatch_ThrowsNotAllowedException()
        {
            var model = new RoomForCreatingDto { Price = 100 };
            var user = new AppUser { Id = "user1", HotelId = 2 };

            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync(user);

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.CreateNewRoomAsync(1, model, "user1", false));
        }

        [Fact]
        public async Task CreateNewRoomAsync_WhenValid_AddsAndSaves()
        {
            var model = new RoomForCreatingDto { Price = 100 };
            var user = new AppUser { Id = "user1", HotelId = 1 };
            var room = new Room { Price = 100 };

            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync(user);
            _mapperMock.Setup(m => m.Map<Room>(model)).Returns(room);
            _roomRepoMock.Setup(r => r.AddAsync(room)).Returns(Task.CompletedTask);
            _roomRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.CreateNewRoomAsync(1, model, "user1", false);

            Assert.Equal(1, result);
            _roomRepoMock.Verify(r => r.AddAsync(room), Times.Once);
            _roomRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        //GetRoomTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetRoomAsync_WhenIdIsLessOrEqualZero_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetRoomAsync(1, invalidId));
        }

        [Fact]
        public async Task GetRoomAsync_WhenRoomNotFound_ThrowsNotFoundException()
        {
            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync((Room)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetRoomAsync(1, 1));
        }

        [Fact]
        public async Task GetRoomAsync_WhenRoomExists_ReturnsMappedDto()
        {
            var room = new Room { Id = 1, HotelId = 1 };
            var expectedDto = new RoomForGettingDto { Id = 1 };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(room);

            _mapperMock.Setup(m => m.Map<RoomForGettingDto>(room)).Returns(expectedDto);

            var result = await _sut.GetRoomAsync(1, 1);

            Assert.NotNull(result);
            Assert.Equal(expectedDto.Id, result.Id);
        }

        //GetAllRoomsOfHotelTests

        [Fact]
        public async Task GetAllRoomsOfHotelAsync_WhenCalled_ReturnsPagedResponse()
        {
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var roomsList = new List<Room> { new Room { Id = 1, HotelId = 1 } };
            var repoResult = (items: (IEnumerable<Room>)roomsList, TotalCount: 1);

            _roomRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Room, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Room, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetAllRoomsOfHotelAsync(1, parameters);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
        }

        //GetAllRoomsTests

        [Fact]
        public async Task GetAllRoomsAsync_WhenCalled_ReturnsPagedResponse()
        {
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var roomsList = new List<Room> { new Room { Id = 1 } };
            var repoResult = (items: (IEnumerable<Room>)roomsList, TotalCount: 1);

            _roomRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Room, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Room, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetAllRoomsAsync(parameters);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
        }

        //GetRoomsByPriceAndAvailabilityTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetRoomsByPriceAndAvailabilityAsync_WhenHotelIdInvalid_ThrowsBadRequestException(int invalidHotelId)
        {
            var searchParams = new RoomForGettingBySearchDto { MinPrice = 10, MaxPrice = 100 };
            var parameters = new PagedRequestDto();

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetRoomsByPriceAndAvailabilityAsync(invalidHotelId, parameters, searchParams));
        }

        [Fact]
        public async Task GetRoomsByPriceAndAvailabilityAsync_WhenMinPriceInvalid_ThrowsBadRequestException()
        {
            var searchParams = new RoomForGettingBySearchDto { MinPrice = 0, MaxPrice = 100 };
            var parameters = new PagedRequestDto();

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetRoomsByPriceAndAvailabilityAsync(1, parameters, searchParams));
        }

        [Fact]
        public async Task GetRoomsByPriceAndAvailabilityAsync_WhenMaxPriceInvalid_ThrowsBadRequestException()
        {
            var searchParams = new RoomForGettingBySearchDto { MinPrice = 10, MaxPrice = 0 };
            var parameters = new PagedRequestDto();

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetRoomsByPriceAndAvailabilityAsync(1, parameters, searchParams));
        }

        [Fact]
        public async Task GetRoomsByPriceAndAvailabilityAsync_WhenValid_ReturnsPagedResponse()
        {
            var searchParams = new RoomForGettingBySearchDto { MinPrice = 10, MaxPrice = 100, Date = DateTime.UtcNow };
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var roomsList = new List<Room> { new Room { Id = 1, Price = 50 } };
            var repoResult = (items: (IEnumerable<Room>)roomsList, TotalCount: 1);

            _roomRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Room, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Room, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetRoomsByPriceAndAvailabilityAsync(1, parameters, searchParams);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
        }

        //UpdateRoomTests

        [Fact]
        public async Task UpdateRoomAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateRoomAsync(1, 1, null, null, "user1", false));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task UpdateRoomAsync_WhenRoomIdInvalid_ThrowsBadRequestException(int invalidRoomId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateRoomAsync(1, invalidRoomId, new RoomForUpdatingDto(), null, "user1", false));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task UpdateRoomAsync_WhenHotelIdInvalid_ThrowsBadRequestException(int invalidHotelId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateRoomAsync(invalidHotelId, 1, new RoomForUpdatingDto(), null, "user1", false));
        }

        [Fact]
        public async Task UpdateRoomAsync_WhenPriceIsLessOrEqualZero_ThrowsNotAllowedException()
        {
            var model = new RoomForUpdatingDto { Price = 0 };
            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.UpdateRoomAsync(1, 1, model, null, "user1", false));
        }

        [Fact]
        public async Task UpdateRoomAsync_WhenRoomNotFound_ThrowsNotFoundException()
        {
            var model = new RoomForUpdatingDto { Price = 100 };
            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync((Room)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.UpdateRoomAsync(1, 1, model, null, "user1", false));
        }

        [Fact]
        public async Task UpdateRoomAsync_WhenUserNotFound_ThrowsBadRequestException()
        {
            var model = new RoomForUpdatingDto { Price = 100 };
            var room = new Room { Id = 1, HotelId = 1 };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(room);

            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateRoomAsync(1, 1, model, null, "user1", false));
        }

        [Fact]
        public async Task UpdateRoomAsync_WhenNotAdminAndHotelMismatch_ThrowsNotAllowedException()
        {
            var model = new RoomForUpdatingDto { Price = 100 };
            var room = new Room { Id = 1, HotelId = 1 };
            var user = new AppUser { Id = "user1", HotelId = 2 };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(room);

            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync(user);

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.UpdateRoomAsync(1, 1, model, null, "user1", false));
        }

        [Fact]
        public async Task UpdateRoomAsync_WhenValidAdmin_UpdatesAndSaves()
        {
            var model = new RoomForUpdatingDto { Price = 100 };
            var room = new Room { Id = 1, HotelId = 1, RoomImages = new List<RoomImage>() };
            var user = new AppUser { Id = "adminId" };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(room);

            _userManagerMock.Setup(u => u.FindByIdAsync("adminId")).ReturnsAsync(user);

            _roomRepoMock.Setup(r => r.Update(room));
            _roomRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.UpdateRoomAsync(1, 1, model, null, "adminId", true);

            Assert.Equal(1, result);
            _roomRepoMock.Verify(r => r.Update(room), Times.Once);
            _roomRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        //DeleteRoomTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task DeleteRoomAsync_WhenHotelIdInvalid_ThrowsBadRequestException(int invalidHotelId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteRoomAsync(invalidHotelId, 1, "user1", false));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task DeleteRoomAsync_WhenRoomIdInvalid_ThrowsBadRequestException(int invalidRoomId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteRoomAsync(1, invalidRoomId, "user1", false));
        }

        [Fact]
        public async Task DeleteRoomAsync_WhenUserNotFound_ThrowsBadRequestException()
        {
            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(new Room());

            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteRoomAsync(1, 1, "user1", false));
        }

        [Fact]
        public async Task DeleteRoomAsync_WhenNotAdminAndHotelMismatch_ThrowsNotAllowedException()
        {
            var room = new Room { Id = 1, HotelId = 1 };
            var user = new AppUser { Id = "user1", HotelId = 2 };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(room);

            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync(user);

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.DeleteRoomAsync(1, 1, "user1", false));
        }

        [Fact]
        public async Task DeleteRoomAsync_WhenRoomNotFound_ThrowsNotFoundException()
        {
            var user = new AppUser { Id = "adminId", HotelId = 1 };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync((Room)null);

            _userManagerMock.Setup(u => u.FindByIdAsync("adminId")).ReturnsAsync(user);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteRoomAsync(1, 1, "adminId", true));
        }

        [Fact]
        public async Task DeleteRoomAsync_WhenActiveReservationExists_ThrowsNotAllowedException()
        {
            var room = new Room
            {
                Id = 1,
                HotelId = 1,
                ReservationRooms = new List<ReservationRoom>
            {
                new ReservationRoom
                {
                    Reservation = new Reservation
                    {
                        CheckInDate = DateTime.UtcNow.AddDays(-1),
                        CheckOutDate = DateTime.UtcNow.AddDays(1)
                    }
                }
            }
            };
            var user = new AppUser { Id = "adminId", HotelId = 1 };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(room);

            _userManagerMock.Setup(u => u.FindByIdAsync("adminId")).ReturnsAsync(user);

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.DeleteRoomAsync(1, 1, "adminId", true));
        }

        [Fact]
        public async Task DeleteRoomAsync_WhenValid_RemovesAndSaves()
        {
            var room = new Room
            {
                Id = 1,
                HotelId = 1,
                ReservationRooms = new List<ReservationRoom>()
            };
            var user = new AppUser { Id = "adminId", HotelId = 1 };

            _roomRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Room, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Room>, IQueryable<Room>>>()))
                .ReturnsAsync(room);

            _userManagerMock.Setup(u => u.FindByIdAsync("adminId")).ReturnsAsync(user);
            _roomRepoMock.Setup(r => r.Remove(room));
            _roomRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.DeleteRoomAsync(1, 1, "adminId", true);

            Assert.Equal(1, result);
            _roomRepoMock.Verify(r => r.Remove(room), Times.Once);
            _roomRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
