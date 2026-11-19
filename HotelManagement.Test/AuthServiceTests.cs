using FluentAssertions;
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Auth;
using HotelManagement.Application.Models.Cloudinary;
using HotelManagement.Application.Models.Guest;
using HotelManagement.Application.Models.Hotel;
using HotelManagement.Application.Services;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Moq;
using System.Linq.Expressions;

namespace HotelManagement.Test
{
    public class AuthServiceTests
    {
        private readonly Mock<UserManager<AppUser>> _userManagerMock;
        private readonly Mock<SignInManager<AppUser>> _signInManagerMock;
        private readonly Mock<RoleManager<IdentityRole>> _roleManagerMock;
        private readonly Mock<IRefreshTokenRepository> _refreshTokenRepoMock;
        private readonly Mock<IJwtTokenGenerator> _jwtTokenGeneratorMock;
        private readonly Mock<IConfiguration> _configurationMock;
        private readonly Mock<IOtpService> _otpServiceMock;
        private readonly Mock<IEmailService> _emailServiceMock;
        private readonly Mock<IHotelService> _hotelServiceMock;
        private readonly Mock<IReservationService> _reservationServiceMock;
        private readonly Mock<IUserPhotoRepo> _userPhotoRepoMock;
        private readonly Mock<ICloudinaryService> _cloudinaryServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly AuthService _sut;

        public AuthServiceTests()
        {
            var userStoreMock = new Mock<IUserStore<AppUser>>();
            _userManagerMock = new Mock<UserManager<AppUser>>(userStoreMock.Object, null, null, null, null, null, null, null, null);

            var contextAccessorMock = new Mock<IHttpContextAccessor>();
            var userClaimsPrincipalFactoryMock = new Mock<IUserClaimsPrincipalFactory<AppUser>>();
            _signInManagerMock = new Mock<SignInManager<AppUser>>(
                _userManagerMock.Object,
                contextAccessorMock.Object,
                userClaimsPrincipalFactoryMock.Object,
                null, null, null, null);

            var roleStoreMock = new Mock<IRoleStore<IdentityRole>>();
            _roleManagerMock = new Mock<RoleManager<IdentityRole>>(roleStoreMock.Object, null, null, null, null);

            _refreshTokenRepoMock = new Mock<IRefreshTokenRepository>();
            _jwtTokenGeneratorMock = new Mock<IJwtTokenGenerator>();
            _configurationMock = new Mock<IConfiguration>();
            _otpServiceMock = new Mock<IOtpService>();
            _emailServiceMock = new Mock<IEmailService>();
            _hotelServiceMock = new Mock<IHotelService>();
            _cloudinaryServiceMock = new Mock<ICloudinaryService>();
            _userPhotoRepoMock = new Mock<IUserPhotoRepo>();
            _reservationServiceMock = new Mock<IReservationService>();
            _mapperMock = new Mock<IMapper>();

            // Matches the exact parameter order of AuthService
            _sut = new AuthService(
                _refreshTokenRepoMock.Object,
                _jwtTokenGeneratorMock.Object,
                _configurationMock.Object,
                _otpServiceMock.Object,
                _emailServiceMock.Object,
                _hotelServiceMock.Object,
                _reservationServiceMock.Object,
                _cloudinaryServiceMock.Object,
                _userPhotoRepoMock.Object,
                _userManagerMock.Object,
                _signInManagerMock.Object,
                _roleManagerMock.Object,
                _mapperMock.Object);
        }

        //RegisterManagerTests

        [Fact]
        public async Task RegisterManagerAsync_WhenHotelNotFound_ThrowsNotFoundException()
        {
            var request = new RegistrationRequestDto { Email = "manager@hotel.com" };
            _hotelServiceMock.Setup(s => s.GetHotelAsync(1)).ReturnsAsync((HotelForGettingDto)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.RegisterManagerAsync(1, request));
        }

        //LoginTests

        [Fact]
        public async Task LoginAsync_WhenUserNotFound_ThrowsBadRequestException()
        {
            var model = new LoginRequestDto { Email = "test@test.com", Password = "Password123!" };
            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.LoginAsync(model));
        }

        [Fact]
        public async Task LoginAsync_WhenEmailNotConfirmed_ThrowsUnauthorizedException()
        {
            var model = new LoginRequestDto { Email = "test@test.com", Password = "Password123!" };
            var user = new AppUser { Email = "test@test.com", EmailConfirmed = false };

            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync(user);

            await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(model));
        }

        [Fact]
        public async Task LoginAsync_WhenUserLockedOut_ThrowsBadRequestException()
        {
            var model = new LoginRequestDto { Email = "test@test.com", Password = "Password123!" };
            var user = new AppUser { Email = "test@test.com", EmailConfirmed = true };
            var signInResult = SignInResult.LockedOut;

            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync(user);
            _signInManagerMock.Setup(s => s.CheckPasswordSignInAsync(user, model.Password, true))
                .ReturnsAsync(signInResult);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.LoginAsync(model));
        }

        [Fact]
        public async Task LoginAsync_WhenPasswordIncorrect_ThrowsBadRequestException()
        {
            var model = new LoginRequestDto { Email = "test@test.com", Password = "WrongPassword" };
            var user = new AppUser { Email = "test@test.com", EmailConfirmed = true };
            var signInResult = SignInResult.Failed;

            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync(user);
            _signInManagerMock.Setup(s => s.CheckPasswordSignInAsync(user, model.Password, true))
                .ReturnsAsync(signInResult);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.LoginAsync(model));
        }

        //LogoutTests

        [Fact]
        public async Task LogoutAsync_WhenUserNotFound_ThrowsNotFoundException()
        {
            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.LogoutAsync("user1"));
        }

        [Fact]
        public async Task LogoutAsync_WhenRefreshTokenNotFound_ThrowsNotFoundException()
        {
            var user = new AppUser { Id = "user1" };
            _userManagerMock.Setup(u => u.FindByIdAsync("user1")).ReturnsAsync(user);
            _refreshTokenRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<RefreshToken, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<RefreshToken>, IQueryable<RefreshToken>>>(x => true)))
                .ReturnsAsync((RefreshToken)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.LogoutAsync("user1"));
        }

        //RefreshTokenTests

        [Fact]
        public async Task RefreshTokenAsync_WhenTokenNotFound_ThrowsBadRequestException()
        {
            _refreshTokenRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<RefreshToken, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<RefreshToken>, IQueryable<RefreshToken>>>(x => true)))
                .ReturnsAsync((RefreshToken)null);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.RefreshTokenAsync("invalid_token"));
        }

        [Fact]
        public async Task RefreshTokenAsync_WhenTokenExpired_ThrowsUnauthorizedException()
        {
            var token = new RefreshToken { Token = "expired_token", ExpiresAt = DateTime.UtcNow.AddDays(-1) };
            _refreshTokenRepoMock.Setup(r => r.GetAsync(
                    It.IsAny<Expression<Func<RefreshToken, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.Is<Func<IQueryable<RefreshToken>, IQueryable<RefreshToken>>>(x => true)))
                .ReturnsAsync(token);

            await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.RefreshTokenAsync("expired_token"));
        }

        //RevokeRefreshTokenTests

        [Fact]
        public async Task RevokeRefreshTokenAsync_WhenTokenNotFound_ThrowsBadRequestException()
        {
            _refreshTokenRepoMock.Setup(r => r.GetAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
                .ReturnsAsync((RefreshToken)null);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.RevokeRefreshTokenAsync("token"));
        }

        [Fact]
        public async Task RevokeRefreshTokenAsync_WhenAlreadyInactive_ThrowsBadRequestException()
        {
            var token = new RefreshToken { Token = "token", RevokedAt = DateTimeOffset.Now.AddDays(-1) };
            _refreshTokenRepoMock.Setup(r => r.GetAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>()))
                .ReturnsAsync(token);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.RevokeRefreshTokenAsync("token"));
        }

        //ConfirmEmailTests

        [Theory]
        [InlineData("", "1234")]
        [InlineData("test@test.com", "")]
        [InlineData(null, "1234")]
        public async Task ConfirmEmailAsync_WhenParametersInvalid_ThrowsBadRequestException(string email, string otp)
        {
            var model = new EmailConfirmationDto { Email = email, Otp = otp };
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.ConfirmEmailAsync(model));
        }

        [Fact]
        public async Task ConfirmEmailAsync_WhenUserNotFound_ThrowsBadRequestException()
        {
            var model = new EmailConfirmationDto { Email = "test@test.com", Otp = "1234" };
            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.ConfirmEmailAsync(model));
        }

        [Fact]
        public async Task ConfirmEmailAsync_WhenOtpInvalid_ThrowsBadRequestException()
        {
            var model = new EmailConfirmationDto { Email = "test@test.com", Otp = "1234" };
            var user = new AppUser { Email = "test@test.com" };

            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync(user);
            _otpServiceMock.Setup(o => o.ValidateOtpAsync("test@test.com", "1234")).ReturnsAsync(false);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.ConfirmEmailAsync(model));
        }

        //PasswordResetRequestTests

        [Fact]
        public async Task PasswordResetRequestAsync_WhenUserNotFound_ThrowsNotFoundException()
        {
            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.PasswordResetRequestAsync("test@test.com"));
        }

        //ResetPasswordTests

        [Fact]
        public async Task ResetPasswordAsync_WhenUserNotFound_ThrowsNotFoundException()
        {
            var model = new PasswordResetDto { Email = "test@test.com", Otp = "1234", NewPassword = "NewPassword123!" };
            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.ResetPasswordAsync(model));
        }

        [Fact]
        public async Task ResetPasswordAsync_WhenOtpInvalid_ThrowsBadRequestException()
        {
            var model = new PasswordResetDto { Email = "test@test.com", Otp = "1234", NewPassword = "NewPassword123!" };
            var user = new AppUser { Email = "test@test.com", FirstName = "John", LastName = "Doe" };

            _userManagerMock.Setup(u => u.FindByEmailAsync("test@test.com")).ReturnsAsync(user);
            _otpServiceMock.Setup(o => o.ValidateOtpAsync("test@test.com", "1234")).ReturnsAsync(false);

            await Assert.ThrowsAsync<BadRequestException>(() => _sut.ResetPasswordAsync(model));
        }

        //GetGuestByIdTests

        [Fact]
        public async Task GetGuestByIdAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _userManagerMock.Setup(u => u.FindByIdAsync("guest1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetGuestByIdAsync("guest1"));
        }

        [Fact]
        public async Task GetGuestByIdAsync_WhenExists_ReturnsMappedDto()
        {
            var user = new AppUser { Id = "guest1" };
            var expectedDto = new GuestForGettingDto { Id = "guest1" };

            _userManagerMock.Setup(u => u.FindByIdAsync("guest1")).ReturnsAsync(user);
            _mapperMock.Setup(m => m.Map<GuestForGettingDto>(user)).Returns(expectedDto);

            var result = await _sut.GetGuestByIdAsync("guest1");

            Assert.NotNull(result);
            Assert.Equal(expectedDto.Id, result.Id);
        }

        //UserPhoto upload tests

        [Fact]
        public async Task UploadUserPhoto_WhenUserIdIsNull_ThrowsBadRequestException()
        {
            // Arrange
            var request = new CloudinaryUploadRequest { File = Mock.Of<IFormFile>(), IsMain = true };

            // Act
            Func<Task> act = async () => await _sut.UploadUserPhoto(null!, request);

            // Assert
            await act.Should().ThrowAsync<BadRequestException>()
                .WithMessage("UserId cannot be null");

            _userManagerMock.Verify(x => x.FindByIdAsync(It.IsAny<string>()), Times.Never);
            _cloudinaryServiceMock.Verify(x => x.UploadUserPhotoAsync(It.IsAny<IFormFile>()), Times.Never);
            _userPhotoRepoMock.Verify(x => x.SaveAsync(), Times.Never);
        }

        [Fact]
        public async Task UploadUserPhoto_WhenImageFileIsNull_ThrowsBadRequestException()
        {
            // Arrange
            var request = new CloudinaryUploadRequest { File = null!, IsMain = true };

            // Act
            Func<Task> act = async () => await _sut.UploadUserPhoto("user-123", request);

            // Assert
            await act.Should().ThrowAsync<BadRequestException>()
                .WithMessage("No Image File Provided");

            _userManagerMock.Verify(x => x.FindByIdAsync(It.IsAny<string>()), Times.Never);
            _cloudinaryServiceMock.Verify(x => x.UploadUserPhotoAsync(It.IsAny<IFormFile>()), Times.Never);
            _userPhotoRepoMock.Verify(x => x.SaveAsync(), Times.Never);
        }

        [Fact]
        public async Task UploadUserPhoto_WhenUserNotFound_ThrowsNotFoundException()
        {
            // Arrange
            var fileMock = new Mock<IFormFile>();
            var request = new CloudinaryUploadRequest { File = fileMock.Object, IsMain = true };

            _userManagerMock
                .Setup(x => x.FindByIdAsync("missing-user"))
                .ReturnsAsync((AppUser?)null);

            // Act
            Func<Task> act = async () => await _sut.UploadUserPhoto("missing-user", request);

            // Assert
            await act.Should().ThrowAsync<NotFoundException>()
                .WithMessage("User not found");

            _cloudinaryServiceMock.Verify(x => x.UploadUserPhotoAsync(It.IsAny<IFormFile>()), Times.Never);
            _userPhotoRepoMock.Verify(x => x.AddAsync(It.IsAny<UserPhoto>()), Times.Never);
            _userPhotoRepoMock.Verify(x => x.SaveAsync(), Times.Never);
        }

        [Fact]
        public async Task UploadUserPhoto_WhenValid_UploadsPhotoMapsAddsToUserAndRepoAndReturnsSavedCount()
        {
            // Arrange
            const string userId = "user-123";
            var fileMock = new Mock<IFormFile>();
            var request = new CloudinaryUploadRequest { File = fileMock.Object, IsMain = true };

            var user = new AppUser
            {
                Id = userId,
                UserPhotos = new List<UserPhoto>()
            };

            var cloudinaryResult = new CloudinaryUploadResult("https://res.cloudinary.com/demo/image/upload/avatar.jpg", "users/avatar");

            var mappedPhoto = new UserPhoto
            {
                Url = cloudinaryResult.Url,
                PublicId = cloudinaryResult.PublicId
            };

            _userManagerMock
                .Setup(x => x.FindByIdAsync(userId))
                .ReturnsAsync(user);

            _cloudinaryServiceMock
                .Setup(x => x.UploadUserPhotoAsync(fileMock.Object))
                .ReturnsAsync(cloudinaryResult);

            _mapperMock
                .Setup(x => x.Map<UserPhoto>(cloudinaryResult))
                .Returns(mappedPhoto);

            _userPhotoRepoMock
                .Setup(x => x.AddAsync(mappedPhoto))
                .Returns(Task.CompletedTask);

            _userPhotoRepoMock
                .Setup(x => x.SaveAsync())
                .ReturnsAsync(1);

            // Act
            var result = await _sut.UploadUserPhoto(userId, request);

            // Assert
            result.Should().Be(1);
            user.UserPhotos.Should().ContainSingle().Which.Should().BeSameAs(mappedPhoto);

            _userPhotoRepoMock.Verify(x => x.AddAsync(mappedPhoto), Times.Once);
            _userPhotoRepoMock.Verify(x => x.SaveAsync(), Times.Once);
        }

        //GetManagerByIdTests

        [Fact]
        public async Task GetManagerByIdAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _userManagerMock.Setup(u => u.FindByIdAsync("mgr1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetManagerByIdAsync("mgr1"));
        }

        [Fact]
        public async Task GetManagerByIdAsync_WhenNotManagerRole_ThrowsNotAllowedException()
        {
            var user = new AppUser { Id = "mgr1" };
            _userManagerMock.Setup(u => u.FindByIdAsync("mgr1")).ReturnsAsync(user);
            _userManagerMock.Setup(u => u.GetRolesAsync(user)).ReturnsAsync(new List<string> { "Guest" });

            await Assert.ThrowsAsync<NotAllowedException>(() => _sut.GetManagerByIdAsync("mgr1"));
        }

        //DeleteManagerTests

        [Fact]
        public async Task DeleteManagerAsync_WhenManagerIdIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteManagerAsync(null));
        }

        [Fact]
        public async Task DeleteManagerAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _userManagerMock.Setup(u => u.FindByIdAsync("mgr1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteManagerAsync("mgr1"));
        }

        //DeleteGuestTests

        [Fact]
        public async Task DeleteGuestAsync_WhenGuestIdIsNull_ThrowsBadRequestException()
        {
            await Assert.ThrowsAsync<BadRequestException>(() => _sut.DeleteGuestAsync(null));
        }

        [Fact]
        public async Task DeleteGuestAsync_WhenNotFound_ThrowsNotFoundException()
        {
            _userManagerMock.Setup(u => u.FindByIdAsync("guest1")).ReturnsAsync((AppUser)null);

            await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteGuestAsync("guest1"));
        }
    }
}