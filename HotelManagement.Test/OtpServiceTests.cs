
using HotelManagement.Application.Services;
using Microsoft.Extensions.Caching.Distributed;
using Moq;
using System.Text;

namespace HotelManagement.Test
{
    public class OtpServiceTests
    {
        private readonly Mock<IDistributedCache> _cacheMock;
        private readonly OtpService _sut;

        public OtpServiceTests()
        {
            _cacheMock = new Mock<IDistributedCache>();
            _sut = new OtpService(_cacheMock.Object);
        }
        //Generate OTP and Save it
        [Fact]
        public async Task GenerateAndSaveOtpAsync_WhenCalled_StoresOtpAndReturnsSixDigitString()
        {
            string capturedKey = null;
            byte[] capturedBytes = null;

            _cacheMock.Setup(c => c.SetAsync(
                    It.IsAny<string>(),
                    It.IsAny<byte[]>(),
                    It.IsAny<DistributedCacheEntryOptions>(),
                    It.IsAny<CancellationToken>()))
                .Callback<string, byte[], DistributedCacheEntryOptions, CancellationToken>((key, bytes, options, token) =>
                {
                    capturedKey = key;
                    capturedBytes = bytes;
                })
                .Returns(Task.CompletedTask);

            var otp = await _sut.GenerateAndSaveOtpAsync("test@example.com");

            Assert.NotNull(otp);
            Assert.Equal(6, otp.Length);
            Assert.True(int.TryParse(otp, out _));
            Assert.Equal("otp:test@example.com", capturedKey);

            var storedOtp = Encoding.UTF8.GetString(capturedBytes);
            Assert.Equal(otp, storedOtp);
        }

        [Fact]
        public async Task GenerateAndSaveOtpAsync_WithCustomExpiration_PassesExpirationToOptions()
        {
            DistributedCacheEntryOptions capturedOptions = null;
            var customExpiration = TimeSpan.FromMinutes(10);

            _cacheMock.Setup(c => c.SetAsync(
                    It.IsAny<string>(),
                    It.IsAny<byte[]>(),
                    It.IsAny<DistributedCacheEntryOptions>(),
                    It.IsAny<CancellationToken>()))
                .Callback<string, byte[], DistributedCacheEntryOptions, CancellationToken>((key, bytes, options, token) =>
                {
                    capturedOptions = options;
                })
                .Returns(Task.CompletedTask);

            await _sut.GenerateAndSaveOtpAsync("test@example.com", customExpiration);

            Assert.NotNull(capturedOptions);
            Assert.Equal(customExpiration, capturedOptions.AbsoluteExpirationRelativeToNow);
        }

        //Validate OTP
        [Fact]
        public async Task ValidateOtpAsync_WhenOtpNotFoundInCache_ReturnsFalse()
        {
            _cacheMock.Setup(c => c.GetAsync("otp:test@example.com", It.IsAny<CancellationToken>()))
                .ReturnsAsync((byte[])null);

            var result = await _sut.ValidateOtpAsync("test@example.com", "123456");

            Assert.False(result);
            _cacheMock.Verify(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ValidateOtpAsync_WhenOtpDoesNotMatch_ReturnsFalse()
        {
            var storedBytes = Encoding.UTF8.GetBytes("654321");
            _cacheMock.Setup(c => c.GetAsync("otp:test@example.com", It.IsAny<CancellationToken>()))
                .ReturnsAsync(storedBytes);

            var result = await _sut.ValidateOtpAsync("test@example.com", "123456");

            Assert.False(result);
            _cacheMock.Verify(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ValidateOtpAsync_WhenOtpMatches_RemovesFromCacheAndReturnsTrue()
        {
            var storedBytes = Encoding.UTF8.GetBytes("123456");
            _cacheMock.Setup(c => c.GetAsync("otp:test@example.com", It.IsAny<CancellationToken>()))
                .ReturnsAsync(storedBytes);

            _cacheMock.Setup(c => c.RemoveAsync("otp:test@example.com", It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var result = await _sut.ValidateOtpAsync("test@example.com", "123456");

            Assert.True(result);
            _cacheMock.Verify(c => c.RemoveAsync("otp:test@example.com", It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
