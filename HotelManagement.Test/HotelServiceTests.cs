using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Cloudinary;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Hotel;
using HotelManagement.Application.Services;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using System.Collections;
using System.Linq.Expressions;

namespace HotelManagement.Test
{
    public class HotelServiceTests
    {
        private readonly Mock<IHotelRepository> _hotelRepoMock;
        private readonly Mock<IHotelImageRepo> _hotelImageRepoMock;
        private readonly Mock<ICloudinaryService> _cloudinaryServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly HotelService _sut;

        public HotelServiceTests()
        {
            _hotelRepoMock = new Mock<IHotelRepository>();
            _cloudinaryServiceMock = new Mock<ICloudinaryService>();
            _mapperMock = new Mock<IMapper>();
            _hotelImageRepoMock = new Mock<IHotelImageRepo>();

            _sut = new HotelService(
                _hotelRepoMock.Object,
                _mapperMock.Object,
                _cloudinaryServiceMock.Object,
                _hotelImageRepoMock.Object
            );
        }

        //Hotel creation tests

        [Fact]
        public async Task CreateNewHotelAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateNewHotelAsync(null));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(6)]
        [InlineData(10)]
        public async Task CreateNewHotelAsync_WhenRatingIsOutOfRange_ThrowsNotAllowedException(int invalidRating)
        {
            var model = new HotelForCreatingDto { Rating = invalidRating };

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.CreateNewHotelAsync(model));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        [InlineData(5)]
        public async Task CreateNewHotelAsync_WhenRatingIsValidWithoutImages_SuccessfullyAddsAndSaves(int validRating)
        {
            var model = new HotelForCreatingDto
            {
                Name = "Grand Hotel",
                Rating = validRating,
                HotelImages = null
            };

            var mappedHotel = new Hotel { Name = "Grand Hotel" };

            _mapperMock.Setup(m => m.Map<Hotel>(model)).Returns(mappedHotel);
            _hotelRepoMock.Setup(r => r.AddAsync(mappedHotel)).Returns(Task.CompletedTask);
            _hotelRepoMock.Setup(r => r.SaveAsync()).ReturnsAsync(1);

            var result = await _sut.CreateNewHotelAsync(model);

            Assert.Equal(1, result);
            _hotelRepoMock.Verify(r => r.AddAsync(mappedHotel), Times.Once);
            _hotelRepoMock.Verify(r => r.SaveAsync(), Times.Once);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        [InlineData(5)]
        public async Task CreateNewHotelAsync_WhenModelIsValidWithoutImages_SuccessfullyAddsAndSaves(int validRating)
        {
            var model = new HotelForCreatingDto
            {
                Name = "Grand Hotel",
                Rating = validRating,
                HotelImages = null
            };

            var mappedHotel = new Hotel { Name = "Grand Hotel", Rating = validRating };

            _mapperMock.Setup(m => m.Map<Hotel>(model)).Returns(mappedHotel);
            _hotelRepoMock.Setup(r => r.AddAsync(mappedHotel)).Returns(Task.CompletedTask);
            _hotelRepoMock.Setup(r => r.SaveAsync()).ReturnsAsync(1);

            var result = await _sut.CreateNewHotelAsync(model);

            Assert.Equal(1, result);
            _hotelRepoMock.Verify(r => r.AddAsync(mappedHotel), Times.Once);
            _hotelRepoMock.Verify(r => r.SaveAsync(), Times.Once);
            _cloudinaryServiceMock.Verify(c => c.UploadHotelImagesAsync(It.IsAny<List<IFormFile>>()), Times.Never);
        }

        [Fact]
        public async Task CreateNewHotelAsync_WhenModelHasImages_UploadsImagesAndSaves()
        {
            var mockFormFile = new Mock<IFormFile>();
            var uploadRequest = new CloudinaryUploadRequest
            {
                File = mockFormFile.Object,
                IsMain = true
            };

            var model = new HotelForCreatingDto
            {
                Name = "Resort Hotel",
                Rating = 4,
                HotelImages = new List<CloudinaryUploadRequest> { uploadRequest }
            };

            var expectedFiles = model.HotelImages.Select(img => img.File).ToList();

            var mappedHotel = new Hotel
            {
                Name = "Resort Hotel",
                Rating = 4,
                HotelImages = new List<HotelImage>()
            };

            var uploadResults = new List<CloudinaryUploadResult>
    {
        new CloudinaryUploadResult("http://cloudinary.com/image.jpg", "sample_public_id")
    };

            var mappedImage = new HotelImage { Url = "http://cloudinary.com/image.jpg" };

            _mapperMock.Setup(m => m.Map<Hotel>(model)).Returns(mappedHotel);
            _cloudinaryServiceMock.Setup(c => c.UploadHotelImagesAsync(It.Is<IEnumerable<IFormFile>>(
                    files => files.SequenceEqual(expectedFiles))))
                .ReturnsAsync(uploadResults);

            _mapperMock.Setup(m => m.Map<HotelImage>(uploadResults[0])).Returns(mappedImage);

            _hotelRepoMock.Setup(r => r.AddAsync(mappedHotel)).Returns(Task.CompletedTask);
            _hotelRepoMock.Setup(r => r.SaveAsync()).ReturnsAsync(1);

            var result = await _sut.CreateNewHotelAsync(model);

            Assert.Equal(1, result);
            Assert.Single(mappedHotel.HotelImages);
            Assert.Equal("http://cloudinary.com/image.jpg", mappedHotel.HotelImages.First().Url);
            Assert.True(mappedHotel.HotelImages.First().IsMain);

            _cloudinaryServiceMock.Verify(c => c.UploadHotelImagesAsync(It.Is<IEnumerable<IFormFile>>(
                files => files.SequenceEqual(expectedFiles))), Times.Once);
            _hotelRepoMock.Verify(r => r.AddAsync(mappedHotel), Times.Once);
            _hotelRepoMock.Verify(r => r.SaveAsync(), Times.Once);
        }

        //Hotel retrieval tests

        //--GetSingle---

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public async Task GetHotelAsync_WhenIdIsLessOrEqualZero_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetHotelAsync(invalidId));

            _hotelRepoMock.Verify(r => r.GetAsync(It.IsAny<Expression<Func<Hotel, bool>>>(),
                                                  It.IsAny<bool>(),
                                                  It.IsAny<CancellationToken>(),
                                                  It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()), Times.Never);
        }

        [Fact]
        public async Task GetHotelAsync_WhenHotelDoesNotExist_ThrowsNotFoundException()
        {
            int hotelId = 99;

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync((Hotel)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetHotelAsync(hotelId));
        }

        [Fact]
        public async Task GetHotelAsync_WhenHotelExists_ReturnsMappedDto()
        {
            int hotelId = 1;

            var existingHotel = new Hotel { Id = hotelId, Name = "Grand Hotel" };
            var expectedDto = new HotelForGettingDto { Id = hotelId, Name = "Grand Hotel" };

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync(existingHotel);

            _mapperMock.Setup(m => m.Map<HotelForGettingDto>(existingHotel))
                       .Returns(expectedDto);

            var result = await _sut.GetHotelAsync(hotelId);

            Assert.NotNull(result);
            Assert.Equal(expectedDto.Id, result.Id);
        }

        //---GetAll---
        [Fact]
        public async Task GetAllHotelsAsync_WhenHotelsExist_ReturnsPagedResponse()
        {
            var parameters = new PagedRequestDto
            {
                PageNumber = 1,
                PageSize = 10,
                SortBy = "Name",
                Ascending = true
            };

            var hotelsList = new List<Hotel>
        {
            new Hotel { Id = 1, Name = "Grand Hotel" },
            new Hotel { Id = 2, Name = "Resort Plaza" }
        };

            var repoResult = (items: (IEnumerable<Hotel>)hotelsList, TotalCount: 2);

            _hotelRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Hotel, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Hotel, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetAllHotelsAsync(parameters);

            Assert.NotNull(result);
            Assert.Equal(2, result.TotalCount);

            _hotelRepoMock.Verify(r => r.GetAllAsync(
                It.IsAny<Expression<Func<Hotel, bool>>>(),
                parameters.PageSize,
                parameters.PageNumber,
                It.IsAny<Expression<Func<Hotel, object>>>(),
                parameters.Ascending,
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>(),
                It.IsAny<Expression<Func<Hotel, object>>[]>()),
                Times.Once);
        }

        [Fact]
        public async Task GetAllHotelsAsync_WhenNoHotelsExist_ReturnsEmptyPagedResponse()
        {
            var parameters = new PagedRequestDto
            {
                PageNumber = 1,
                PageSize = 10
            };

            var emptyList = new List<Hotel>();
            var repoResult = (items: (IEnumerable<Hotel>)emptyList, TotalCount: 0);

            _hotelRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Hotel, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Hotel, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetAllHotelsAsync(parameters);

            Assert.NotNull(result);
            Assert.Equal(0, result.TotalCount);

            _hotelRepoMock.Verify(r => r.GetAllAsync(
                It.IsAny<Expression<Func<Hotel, bool>>>(),
                parameters.PageSize,
                parameters.PageNumber,
                It.IsAny<Expression<Func<Hotel, object>>>(),
                parameters.Ascending,
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>(),
                It.IsAny<Expression<Func<Hotel, object>>[]>()),
                Times.Once);
        }

        //GetHotelWithManagerTests

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetHotelWithManagerAsync_WhenIdIsLessOrEqualZero_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetHotelWithManagerAsync(invalidId));
        }

        [Fact]
        public async Task GetHotelWithManagerAsync_WhenHotelDoesNotExist_ThrowsNotFoundException()
        {
            _hotelRepoMock.Setup(r => r.GetAsync(
            It.IsAny<Expression<Func<Hotel, bool>>>(),
            It.IsAny<bool>(),
            It.IsAny<CancellationToken>(),
            It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
            .ReturnsAsync((Hotel)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetHotelWithManagerAsync(1));
        }

        [Fact]
        public async Task GetHotelWithManagerAsync_WhenHotelExists_ReturnsMappedDto()
        {
            int hotelId = 1;
            var existingHotel = new Hotel { Id = hotelId, Name = "Grand Hotel" };
            var expectedDto = new HotelWithManagerForGettingDto { Id = hotelId, Name = "Grand Hotel" };

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync(existingHotel);

            _mapperMock.Setup(m => m.Map<HotelWithManagerForGettingDto>(existingHotel))
                       .Returns(expectedDto);

            var result = await _sut.GetHotelWithManagerAsync(hotelId);

            Assert.NotNull(result);
            Assert.Equal(expectedDto.Id, result.Id);
        }

        //DeleteHotelTests

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public async Task DeleteHotelAsync_WhenIdIsLessOrEqualZero_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteHotelAsync(invalidId));
        }

        [Fact]
        public async Task DeleteHotelAsync_WhenHotelDoesNotExist_ThrowsNotFoundException()
        {
            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync((Hotel)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteHotelAsync(1));
        }

        [Fact]
        public async Task DeleteHotelAsync_WhenRoomsAreNotEmpty_ThrowsNotAllowedException()
        {
            var hotel = new Hotel
            {
                Id = 1,
                Rooms = new List<Room> { new Room { Id = 1 } }
            };

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync(hotel);

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.DeleteHotelAsync(1));
        }

        [Fact]
        public async Task DeleteHotelAsync_WhenActiveReservationsExist_ThrowsNotAllowedException()
        {
            var hotel = new Hotel
            {
                Id = 1,
                Rooms = new List<Room>
            {
                new Room
                {
                    Id = 1,
                    ReservationRooms = new List<ReservationRoom>
                    {
                        new ReservationRoom
                        {
                            Reservation = new Reservation
                            {
                                CheckOutDate = DateTime.UtcNow.AddDays(5)
                            }
                        }
                    }
                }
            }
            };

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync(hotel);

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.DeleteHotelAsync(1));
        }

        [Fact]
        public async Task DeleteHotelAsync_WhenValid_RemovesAndSaves()
        {
            var hotel = new Hotel
            {
                Id = 1,
                Rooms = new List<Room>()
            };

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync(hotel);

            _hotelRepoMock.Setup(r => r.Remove(hotel));
            _hotelRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.DeleteHotelAsync(1);

            Assert.Equal(1, result);
            _hotelRepoMock.Verify(r => r.Remove(hotel), Times.Once);
            _hotelRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        //GetAllHotelsBySearchParamsTests

        [Fact]
        public async Task GetAllHotelsBySearchParamsAsync_WhenCalled_ReturnsPagedResponse()
        {
            var searchParams = new HotelForGettingBySearchDto { City = "Tbilisi" };
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var hotelsList = new List<Hotel> { new Hotel { Id = 1, City = "Tbilisi" } };
            var repoResult = (items: (IEnumerable<Hotel>)hotelsList, TotalCount: 1);

            _hotelRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Hotel, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Hotel, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetAllHotelsBySearchParamsAsync(searchParams, parameters);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
            _hotelRepoMock.Verify(r => r.GetAllAsync(
                It.IsAny<Expression<Func<Hotel, bool>>>(),
                parameters.PageSize,
                parameters.PageNumber,
                It.IsAny<Expression<Func<Hotel, object>>>(),
                parameters.Ascending,
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>(),
                It.IsAny<Expression<Func<Hotel, object>>[]>()),
                Times.Once);
        }

        //UpdateHotelTests

        [Theory]
        [InlineData(0)]
        [InlineData(-2)]
        public async Task UpdateHotelAsync_WhenIdIsLessOrEqualZero_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateHotelAsync(invalidId, new HotelForUpdatingDto(), null, "user1", false));
        }

        [Fact]
        public async Task UpdateHotelAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateHotelAsync(1, null, null, "user1", false));
        }

        [Fact]
        public async Task UpdateHotelAsync_WhenRatingIsLessThanZero_ThrowsBadRequestException()
        {
            var model = new HotelForUpdatingDto { Rating = -1 };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateHotelAsync(1, model, null, "user1", false));
        }

        [Fact]
        public async Task UpdateHotelAsync_WhenHotelNotFound_ThrowsNotFoundException()
        {
            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync((Hotel)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.UpdateHotelAsync(1, new HotelForUpdatingDto(), null, "user1", false));
        }

        [Fact]
        public async Task UpdateHotelAsync_WhenNotAdminAndNotManager_ThrowsNotAllowedException()
        {
            var hotel = new Hotel
            {
                Id = 1,
                Managers = new List<AppUser>()
            };

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync(hotel);

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.UpdateHotelAsync(1, new HotelForUpdatingDto(), null, "user1", false));
        }

        [Fact]
        public async Task UpdateHotelAsync_WhenValidAdmin_UpdatesAndSaves()
        {
            var hotel = new Hotel
            {
                Id = 1,
                Managers = new List<AppUser>(),
                HotelImages = new List<HotelImage>()
            };

            _hotelRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Hotel, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Func<IQueryable<Hotel>, IQueryable<Hotel>>>()))
                .ReturnsAsync(hotel);

            _hotelRepoMock.Setup(r => r.Update(hotel));
            _hotelRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.UpdateHotelAsync(1, new HotelForUpdatingDto(), null, "adminId", true);

            Assert.Equal(1, result);
            _hotelRepoMock.Verify(r => r.Update(hotel), Times.Once);
            _hotelRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}