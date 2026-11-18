
using HotelManagement.Application.Services;
using HotelManagement.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Moq;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace HotelManagement.Test
{
    public class JwtTokenGeneratorTests
    {
        private readonly Mock<IConfiguration> _configurationMock;
        private readonly JwtTokenGenerator _sut;

        public JwtTokenGeneratorTests()
        {
            _configurationMock = new Mock<IConfiguration>();

            _configurationMock.Setup(c => c["JWT:Secret"]).Returns("super_secret_key_that_is_long_enough_for_hmac_sha_512_security_requirements_1234567890");
            _configurationMock.Setup(c => c["JWT:Issuer"]).Returns("TestIssuer");
            _configurationMock.Setup(c => c["JWT:Audience"]).Returns("TestAudience");
            _configurationMock.Setup(c => c["JWT:AccessTokenExpiryMinutes"]).Returns("15");

            _sut = new JwtTokenGenerator(_configurationMock.Object);
        }

        //AccessToken
        [Fact]
        public void GenerateAccessToken_WhenCalled_ReturnsValidTokenWithExpectedClaims()
        {
            var user = new AppUser { Id = "user-123", Email = "test@example.com" };
            var roles = new List<string> { "Admin", "Manager" };

            var tokenString = _sut.GenerateAccessToken(user, roles);

            Assert.False(string.IsNullOrWhiteSpace(tokenString));

            var handler = new JwtSecurityTokenHandler();
            var jwtToken = handler.ReadJwtToken(tokenString);

            Assert.Equal("TestIssuer", jwtToken.Issuer);
            Assert.Contains("TestAudience", jwtToken.Audiences);
            Assert.Equal("user-123", jwtToken.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
            Assert.Equal("test@example.com", jwtToken.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value);

            var userRoles = jwtToken.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            Assert.Contains("Admin", userRoles);
            Assert.Contains("Manager", userRoles);
        }

        [Fact]
        public void GenerateAccessToken_WhenSecretMissing_ThrowsArgumentNullException()
        {
            _configurationMock.Setup(c => c["JWT:Secret"]).Returns((string)null);
            var user = new AppUser { Id = "user-123", Email = "test@example.com" };

            Assert.Throws<ArgumentNullException>(() => _sut.GenerateAccessToken(user, new List<string>()));
        }

        [Fact]
        public void GenerateAccessToken_WhenUserIsNull_ThrowsNullReferenceException()
        {
            Assert.Throws<NullReferenceException>(() => _sut.GenerateAccessToken(null, new List<string>()));
        }

        [Fact]
        public void GenerateAccessToken_WhenRolesIsNull_ThrowsArgumentNullException()
        {
            var user = new AppUser { Id = "user-123", Email = "test@example.com" };

            Assert.Throws<ArgumentNullException>(() => _sut.GenerateAccessToken(user, null));
        }

        //RefreshToken
        [Fact]
        public void GenerateRefreshToken_WhenCalled_ReturnsUniqueValidBase64String()
        {
            var token1 = _sut.GenerateRefreshToken();
            var token2 = _sut.GenerateRefreshToken();

            Assert.False(string.IsNullOrWhiteSpace(token1));
            Assert.False(string.IsNullOrWhiteSpace(token2));
            Assert.NotEqual(token1, token2);

            var bytes1 = Convert.FromBase64String(token1);
            var bytes2 = Convert.FromBase64String(token2);

            Assert.Equal(64, bytes1.Length);
            Assert.Equal(64, bytes2.Length);
        }
    }
}
