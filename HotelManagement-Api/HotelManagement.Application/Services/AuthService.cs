using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Contracts.Service;
using HotelManagement.Application.Exceptions;
using HotelManagement.Application.Models.Auth;
using HotelManagement.Application.Models.Cloudinary;
using HotelManagement.Application.Models.Guest;
using HotelManagement.Application.Models.Manager;
using HotelManagement.Domain.Entities;
using MapsterMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HotelManagement.Application.Services
{
    public class AuthService(
        IRefreshTokenRepository refreshTokenRepo,
        IJwtTokenGenerator jwtGenerator,
        IConfiguration config,
        IOtpService otpService,
        IEmailService emailService,
        IHotelService hotelService,
        IReservationService reservationService,
        ICloudinaryService cloudinaryService,
        IUserPhotoRepo userPhotoRepo,
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        RoleManager<IdentityRole> roleManager,
        IMapper mapper
        ) : IAuthService
    {
        private const string _adminRole = "Admin";
        private const string _managerRole = "Manager";
        private const string _guestRole = "Guest";
        private const string _emailConfirmationPurpose = "confirm-email";
        private const string _passwordRequestPurpose = "reset-password";
        private const string _confirmEmailTitle = "Account Verification";

        public async Task<string> RegisterGuestAsync(RegistrationRequestDto request)
        {
            return await RegisterUserAsync(
                request,
                _guestRole);
        }

        public async Task<string> RegisterManagerAsync(int hotelId, RegistrationRequestDto request)
        {
            var hotel = await hotelService.GetHotelAsync(hotelId);

            if (hotel is null) throw new NotFoundException("Hotel with the given Id not found");
            
            var userId = await RegisterUserAsync(
                request,
                _managerRole);

            var manager = await userManager.FindByIdAsync(userId);

            if(manager is null) throw new NotFoundException($"Manager '{manager.FirstName} {manager.LastName}' not found");

            manager.HotelId = hotel.Id;
            await userManager.UpdateAsync(manager);
            return userId;
        }

        public async Task<string> RegisterAdminAsync(RegistrationRequestDto request)
        {
            return await RegisterUserAsync(
                request,
                _adminRole);
        }
        
        public async Task<LoginResponseDto> LoginAsync(LoginRequestDto loginRequestDto)
        {
            var user = await userManager.FindByEmailAsync(loginRequestDto.Email.Trim());

            if (user == null)
                throw new BadRequestException("User with provided credentials not found");

            if (!user.EmailConfirmed)
                throw new UnauthorizedException("Unable to sign in with locked account. Check your email and activate account first");

            var result = await signInManager.CheckPasswordSignInAsync(user, loginRequestDto.Password, lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                throw new BadRequestException("Your account has been locked out due to multiple failed login attempts. Please try again later.");
            }

            if (!result.Succeeded)
            {
                throw new BadRequestException("Username or Password is incorrect");
            }

            var roles = await userManager.GetRolesAsync(user);

            return await GenerateTokenPairAsync(user, roles);
        }

        public async Task LogoutAsync(string userId)
        {
            var user = await userManager.FindByIdAsync(userId);

            if (user is null) throw new NotFoundException("User not found");

            var refreshToken = await refreshTokenRepo.GetAsync(
                filter: rt => rt.UserId == userId);

            if (refreshToken is null) throw new NotFoundException("RefreshToken not found");

            refreshToken.RevokedAt = DateTime.UtcNow;

            await refreshTokenRepo.SaveAsync();
        }

        public async Task<LoginResponseDto> RefreshTokenAsync(string refreshToken)
        {
            var existing = await refreshTokenRepo.GetAsync(
                x => x.Token == refreshToken,
                include: q => q.Include(x => x.User));

            if (existing == null)
                throw new BadRequestException("Invalid refresh token");

            if (!existing.IsActive)
                throw new UnauthorizedException(
                    existing.IsExpired ? "Refresh token has expired" : "Refresh token has been revoked");

            existing.RevokedAt = DateTimeOffset.Now;

            var roles = await userManager.GetRolesAsync(existing.User);
            var response = await GenerateTokenPairAsync(existing.User, roles);

            await refreshTokenRepo.SaveAsync();

            return response;
        }

        public async Task RevokeRefreshTokenAsync(string refreshToken)
        {
            var existing = await refreshTokenRepo.GetAsync(x => x.Token == refreshToken);

            if (existing == null)
                throw new BadRequestException("Invalid refresh token");

            if (!existing.IsActive)
                throw new BadRequestException("Token is already inactive");

            existing.RevokedAt = DateTimeOffset.Now;
            await refreshTokenRepo.SaveAsync();
        }

        public async Task EmailConfirmationOtpRequestAsync(string userEmail)
        {
            var user = await userManager.FindByEmailAsync(userEmail);

            if(user is null) throw new NotFoundException("User not found");

            var email = await SendEmailAsync(user.Email, _emailConfirmationPurpose);
        }

        public async Task ConfirmEmailAsync(EmailConfirmationDto model)
        {
            if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrWhiteSpace(model.Otp))
                throw new BadRequestException(
                    "User id and otp are required parameters for email confirmation");

            var user = await userManager.FindByEmailAsync(model.Email);

            if (user == null)
                throw new BadRequestException("User not found");

            var isValidOtp = await otpService.ValidateOtpAsync(user.Email, _emailConfirmationPurpose, model.Otp);

            if (!isValidOtp) throw new BadRequestException("Invalid or expired activation code");

            user.EmailConfirmed = true;
            var updateResult = await userManager.UpdateAsync(user);

            if (!updateResult.Succeeded) throw new BadRequestException(updateResult.Errors.First().Description);

            await userManager.SetLockoutEnabledAsync(user, true);
            await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.Now);
            await userManager.ResetAccessFailedCountAsync(user);
        }

        public async Task PasswordResetRequestAsync(string userEmail)
        {
            var user = await userManager.FindByEmailAsync(userEmail);

            if (user is null) throw new NotFoundException("User not found");

            var email = await SendEmailAsync(user.Email, _passwordRequestPurpose);
        }

        public async Task ResetPasswordAsync(PasswordResetDto model)
        {
            var user = await userManager.FindByEmailAsync(model.Email);

            if (user is null) throw new NotFoundException("User Not Fount");

            var isValidOtp = await otpService.ValidateOtpAsync(user.Email, _passwordRequestPurpose, model.Otp);

            if (!isValidOtp) throw new BadRequestException("Invalid or expired activation code");

            var token = await userManager.GeneratePasswordResetTokenAsync(user);

            var result = await userManager.ResetPasswordAsync(user, token, model.NewPassword);

            if (!result.Succeeded) throw new BadRequestException(result.Errors.First().Description);
        }

        public async Task<GuestForGettingDto> GetGuestByIdAsync(string guestId)
        {
            var guest = await userManager.Users
                .Include(u => u.UserPhotos)
                .FirstOrDefaultAsync(u => u.Id == guestId);

            if (guest is null) throw new NotFoundException("Guest not found");

            
            return mapper.Map<GuestForGettingDto>(guest);
        }

        public async Task<int> UploadUserPhoto(string userId, IFormFile image)
        {
            if (userId is null) throw new BadRequestException("UserId cannot be null");
            if (image is null) throw new BadRequestException("No Image File Provided");

            var user = await userManager.FindByIdAsync(userId);

            if (user is null) throw new NotFoundException("User not found");

            var uploadResult = await cloudinaryService.UploadUserPhotoAsync(image);

            var mappedImage = mapper.Map<UserPhoto>(uploadResult);

            user.UserPhotos.Add(mappedImage);

            await userPhotoRepo.AddAsync(mappedImage);
            return await userPhotoRepo.SaveAsync();
        }

        public async Task<ManagerForGettingDto> GetManagerByIdAsync(string managerId)
        {
            var manager = await userManager.FindByIdAsync(managerId);

            if (manager is null) throw new NotFoundException("Manager not found");

            var roles = await userManager.GetRolesAsync(manager);

            if (!roles.Contains("Manager")) throw new NotAllowedException("The given user is not a manager");

            return mapper.Map<ManagerForGettingDto>(manager);
        }

        public async Task<int> DeleteManagerAsync(string managerId)
        {
            if (managerId is null) throw new BadRequestException("ManagerId cannot be null");

            var manager = await userManager.FindByIdAsync(managerId);

            if (manager is null) throw new NotFoundException($"Manager '{managerId}' Not Found");

            var roles = await userManager.GetRolesAsync(manager);

            if (!roles.Contains("Manager")) throw new NotAllowedException("The Specified user is not a Manager");

            var hotel = await hotelService.GetHotelWithManagerAsync(manager.HotelId);

            if (hotel is null) throw new NotFoundException($"Hotel with the Id {manager.HotelId} not found");

            if (hotel.Managers.Any(m => m.Id == manager.Id) || hotel.Managers.Count == 1) throw new NotAllowedException("The hotel must have another manager before this manager can be deleted");

            var result = await userManager.DeleteAsync(manager);

            if (!result.Succeeded) throw new BadRequestException(result.Errors.First().Description);

            return 1;
        }

        public async Task<int> DeleteGuestAsync(string guestId)
        {
            if (guestId is null) throw new BadRequestException("GuestId cannot be null");

            var guest = await userManager.FindByIdAsync(guestId);

            if (guest is null) throw new NotFoundException($"Guest '{guestId}' Not Found");

            var roles = await userManager.GetRolesAsync(guest);

            if (!roles.Contains("Guest")) throw new NotAllowedException("The specified user is not a Guest");

            var result = await reservationService.HasActiveOrUpcomingReservations(guestId);

            if (result != false) throw new NotFoundException($"The guest '{guest.FirstName} {guest.LastName}' doesnt have any reservations");

            await userManager.DeleteAsync(guest);

            return 1;
        }

        //Private Helpers
        private async Task<LoginResponseDto> GenerateTokenPairAsync(AppUser user, IList<string> roles)
        {
            var accessToken = jwtGenerator.GenerateAccessToken(user, roles);

            var refreshToken = new RefreshToken
            {
                Token = jwtGenerator.GenerateRefreshToken(),
                UserId = user.Id,
                CreatedAt = DateTimeOffset.Now,
                ExpiresAt = DateTimeOffset.Now.AddDays(int.Parse(config["Jwt:RefreshTokenExpiryDays"]))
            };

            await refreshTokenRepo.AddAsync(refreshToken);
            await refreshTokenRepo.SaveAsync();

            return new LoginResponseDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken.Token
            };
        }
        private static string EmailConfirmationBody(string otp)
        {
            return $@"
                <h2>Account Verification</h2>
                <p>Please use the following 6-digit verification code to verify your account:</p>
                <h1 style=""letter-spacing: 5px; color: #2d3748;"">{otp}</h1>
                <p>This code will expire in 5 minutes.</p>";
        }
        private async Task EnsureRoleExistsAsync(string role)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }
        private async Task<bool> SendEmailAsync(string email, string purpose)
        {
            var otp = await otpService.GenerateAndSaveOtpAsync(email, purpose, TimeSpan.FromMinutes(5));

            var emailResponse = await emailService.Send(
                email,
                _confirmEmailTitle,
                EmailConfirmationBody(otp));

            if (!emailResponse.success)
                throw new InternalServerException(emailResponse.error.Message);

            return true;
        }
        private async Task<string> RegisterUserAsync(RegistrationRequestDto registrationRequestDto, string role)  
        {
            var user = mapper.Map<AppUser>(registrationRequestDto);

            user.EmailConfirmed = false;
            user.LockoutEnabled = false;
            user.LockoutEnd = null;

            var result = await userManager.CreateAsync(
                user,
                registrationRequestDto.Password);

            if (!result.Succeeded)
                throw new BadRequestException(result.Errors.First().Description);

            await EnsureRoleExistsAsync(role);

            await userManager.AddToRoleAsync(user, role);

            var email = await SendEmailAsync(user.Email, _emailConfirmationPurpose);

            if (!email) throw new BadRequestException("Email Couldn't be sent");

            return user.Id;
        }
    }
}
