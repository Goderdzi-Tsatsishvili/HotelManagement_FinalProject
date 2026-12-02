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
        public async Task GenerateAndSaveOtpAsync_WhenCalled_GeneratesSixDigitOtpAndSavesWithScopedKey()
        {
            const string email = "user@example.com";
            const string purpose = "confirm-email";
            string? capturedKey = null;
            string? capturedValue = null;
            DistributedCacheEntryOptions? capturedOptions = null;

            _cacheMock
                .Setup(c => c.SetAsync(
                    It.IsAny<string>(),
                    It.IsAny<byte[]>(),
                    It.IsAny<DistributedCacheEntryOptions>(),
                    It.IsAny<CancellationToken>()))
                .Callback<string, byte[], DistributedCacheEntryOptions, CancellationToken>((key, bytes, opts, _) =>
                {
                    capturedKey = key;
                    capturedValue = Encoding.UTF8.GetString(bytes);
                    capturedOptions = opts;
                })
                .Returns(Task.CompletedTask);

            var otp = await _sut.GenerateAndSaveOtpAsync(email, purpose);

            Assert.NotNull(otp);
            Assert.Equal(6, otp.Length);
            Assert.True(int.TryParse(otp, out _));

            Assert.Equal($"otp:{purpose}:{email}", capturedKey);
            Assert.Equal(otp, capturedValue);
            Assert.NotNull(capturedOptions);
            Assert.Equal(TimeSpan.FromMinutes(5), capturedOptions!.AbsoluteExpirationRelativeToNow);
        }

        [Fact]
        public async Task GenerateAndSaveOtpAsync_WhenCustomExpirationProvided_UsesCustomExpiration()
        {
            const string email = "user@example.com";
            const string purpose = "reset-password";
            var customExpiration = TimeSpan.FromMinutes(10);
            DistributedCacheEntryOptions? capturedOptions = null;

            _cacheMock
                .Setup(c => c.SetAsync(
                    $"otp:{purpose}:{email}",
                    It.IsAny<byte[]>(),
                    It.IsAny<DistributedCacheEntryOptions>(),
                    It.IsAny<CancellationToken>()))
                .Callback<string, byte[], DistributedCacheEntryOptions, CancellationToken>((_, _, opts, _) =>
                {
                    capturedOptions = opts;
                })
                .Returns(Task.CompletedTask);

            await _sut.GenerateAndSaveOtpAsync(email, purpose, customExpiration);

            Assert.NotNull(capturedOptions);
            Assert.Equal(customExpiration, capturedOptions!.AbsoluteExpirationRelativeToNow);
        }

        [Fact]
        public async Task ValidateOtpAsync_WhenOtpMatchesPurposeAndEmail_RemovesKeyAndReturnsTrue()
        {
            const string email = "user@example.com";
            const string purpose = "confirm-email";
            const string otp = "482910";
            var expectedKey = $"otp:{purpose}:{email}";

            _cacheMock
                .Setup(c => c.GetAsync(expectedKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Encoding.UTF8.GetBytes(otp));

            _cacheMock
                .Setup(c => c.RemoveAsync(expectedKey, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var result = await _sut.ValidateOtpAsync(email, purpose, otp);

            Assert.True(result);
            _cacheMock.Verify(c => c.RemoveAsync(expectedKey, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ValidateOtpAsync_WhenPurposeDoesNotMatch_ReturnsFalseAndDoesNotRemove()
        {
            const string email = "user@example.com";
            const string issuedPurpose = "confirm-email";
            const string requestedPurpose = "reset-password";
            const string otp = "482910";

            _cacheMock
                .Setup(c => c.GetAsync($"otp:{issuedPurpose}:{email}", It.IsAny<CancellationToken>()))
                .ReturnsAsync(Encoding.UTF8.GetBytes(otp));

            _cacheMock
                .Setup(c => c.GetAsync($"otp:{requestedPurpose}:{email}", It.IsAny<CancellationToken>()))
                .ReturnsAsync((byte[]?)null);

            var result = await _sut.ValidateOtpAsync(email, requestedPurpose, otp);

            Assert.False(result);
            _cacheMock.Verify(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ValidateOtpAsync_WhenOtpIsInvalidOrMissing_ReturnsFalseAndDoesNotRemove()
        {
            const string email = "user@example.com";
            const string purpose = "reset-password";
            var expectedKey = $"otp:{purpose}:{email}";

            _cacheMock
                .Setup(c => c.GetAsync(expectedKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Encoding.UTF8.GetBytes("111111"));

            var result = await _sut.ValidateOtpAsync(email, purpose, "999999");

            Assert.False(result);
            _cacheMock.Verify(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}