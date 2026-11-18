
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Common;
using HotelManagement.Application.Models.Review;
using HotelManagement.Application.Services;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Moq;
using System.Linq.Expressions;

namespace HotelManagement.Test
{
    public class ReviewServiceTests
    {
        private readonly Mock<IReviewRepo> _reviewRepoMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly ReviewService _sut;

        public ReviewServiceTests()
        {
            _reviewRepoMock = new Mock<IReviewRepo>();
            _mapperMock = new Mock<IMapper>();

            _sut = new ReviewService(
                _reviewRepoMock.Object,
                _mapperMock.Object);
        }

        //CreateReviewTests

        [Fact]
        public async Task CreateReviewAsync_WhenGuestIdIsNull_ThrowsBadRequestException()
        {
            var model = new ReviewForCreatingDto { Rating = 5 };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReviewAsync(null, 1, model));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task CreateReviewAsync_WhenHotelIdInvalid_ThrowsBadRequestException(int invalidHotelId)
        {
            var model = new ReviewForCreatingDto { Rating = 5 };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReviewAsync("guest1", invalidHotelId, model));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(6)]
        public async Task CreateReviewAsync_WhenRatingInvalid_ThrowsBadRequestException(int invalidRating)
        {
            var model = new ReviewForCreatingDto { Rating = invalidRating };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReviewAsync("guest1", 1, model));
        }

        [Fact]
        public async Task CreateReviewAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.CreateReviewAsync("guest1", 1, null));
        }

        [Fact]
        public async Task CreateReviewAsync_WhenValid_AddsAndSaves()
        {
            var model = new ReviewForCreatingDto { Rating = 4, Comment = "Great hotel!" };
            var review = new Review { Id = 1, Rating = 4 };

            _mapperMock.Setup(m => m.Map<Review>(model)).Returns(review);
            _reviewRepoMock.Setup(r => r.AddAsync(review)).Returns(Task.CompletedTask);
            _reviewRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.CreateReviewAsync("guest1", 1, model);

            Assert.Equal(1, result);
            _reviewRepoMock.Verify(r => r.AddAsync(review), Times.Once);
            _reviewRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        //GetReviewTests

        [Fact]
        public async Task GetReviewAsync_WhenGuestIdIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetReviewAsync(null, 1));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetReviewAsync_WhenReviewIdInvalid_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetReviewAsync("guest1", invalidId));
        }

        [Fact]
        public async Task GetReviewAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _reviewRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Review, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<Review>, IQueryable<Review>>>(x => true)))
                .ReturnsAsync((Review)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetReviewAsync("guest1", 1));
        }

        [Fact]
        public async Task GetReviewAsync_WhenExists_ReturnsMappedDto()
        {
            var review = new Review { Id = 1, GuestId = "guest1" };
            var expectedDto = new ReviewForGettingDto { Id = 1 };

            _reviewRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Review, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<Review>, IQueryable<Review>>>(x => true)))
                .ReturnsAsync(review);

            _mapperMock.Setup(m => m.Map<ReviewForGettingDto>(review)).Returns(expectedDto);

            var result = await _sut.GetReviewAsync("guest1", 1);

            Assert.NotNull(result);
            Assert.Equal(expectedDto.Id, result.Id);
        }

        //GetReviewsTests

        [Fact]
        public async Task GetReviewsAsync_WhenCalled_ReturnsPagedResponse()
        {
            var parameters = new PagedRequestDto { PageNumber = 1, PageSize = 10 };
            var list = new List<Review> { new Review { Id = 1, GuestId = "guest1" } };
            var repoResult = (items: (IEnumerable<Review>)list, TotalCount: 1);

            _reviewRepoMock.Setup(r => r.GetAllAsync(
                    It.IsAny<Expression<Func<Review, bool>>>(),
                    It.IsAny<int?>(),
                    It.IsAny<int?>(),
                    It.IsAny<Expression<Func<Review, object>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<bool>(),
                    It.IsAny<Expression<Func<Review, object>>[]>()))
                .ReturnsAsync(repoResult);

            var result = await _sut.GetReviewsAsync("guest1", parameters);

            Assert.NotNull(result);
            Assert.Equal(1, result.TotalCount);
        }

        //UpdateReviewTests

        [Fact]
        public async Task UpdateReviewAsync_WhenGuestIdIsNull_ThrowsBadRequestException()
        {
            var model = new ReviewForUpdatingDto { Rating = 5 };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateReviewAsync(null, 1, model));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task UpdateReviewAsync_WhenReviewIdInvalid_ThrowsBadRequestException(int invalidId)
        {
            var model = new ReviewForUpdatingDto { Rating = 5 };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateReviewAsync("guest1", invalidId, model));
        }

        [Fact]
        public async Task UpdateReviewAsync_WhenModelIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateReviewAsync("guest1", 1, null));
        }

        [Fact]
        public async Task UpdateReviewAsync_WhenNotFound_ThrowsNotFoundException()
        {
            var model = new ReviewForUpdatingDto { Rating = 5 };

            _reviewRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Review, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<Review>, IQueryable<Review>>>(x => true)))
                .ReturnsAsync((Review)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.UpdateReviewAsync("guest1", 1, model));
        }

        [Fact]
        public async Task UpdateReviewAsync_WhenValid_UpdatesAndSaves()
        {
            var model = new ReviewForUpdatingDto { Rating = 5 };
            var review = new Review { Id = 1, GuestId = "guest1" };

            _reviewRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Review, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<Review>, IQueryable<Review>>>(x => true)))
                .ReturnsAsync(review);

            _reviewRepoMock.Setup(r => r.Update(review));
            _reviewRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.UpdateReviewAsync("guest1", 1, model);

            Assert.Equal(1, result);
            _reviewRepoMock.Verify(r => r.Update(review), Times.Once);
            _reviewRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        //DeleteReviewTests

        [Fact]
        public async Task DeleteReviewAsync_WhenGuestIdIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteReviewAsync(null, 1));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task DeleteReviewAsync_WhenReviewIdInvalid_ThrowsBadRequestException(int invalidId)
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteReviewAsync("guest1", invalidId));
        }

        [Fact]
        public async Task DeleteReviewAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _reviewRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Review, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<Review>, IQueryable<Review>>>(x => true)))
                .ReturnsAsync((Review)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteReviewAsync("guest1", 1));
        }

        [Fact]
        public async Task DeleteReviewAsync_WhenValid_RemovesAndSaves()
        {
            var review = new Review { Id = 1, GuestId = "guest1" };

            _reviewRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<Review, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<Review>, IQueryable<Review>>>(x => true)))
                .ReturnsAsync(review);

            _reviewRepoMock.Setup(r => r.Remove(review));
            _reviewRepoMock.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _sut.DeleteReviewAsync("guest1", 1);

            Assert.Equal(1, result);
            _reviewRepoMock.Verify(r => r.Remove(review), Times.Once);
            _reviewRepoMock.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
