
using HotelManagement.Application.Models.Auth;
using HotelManagement.Application.Models.Cloudinary;
using HotelManagement.Application.Models.Guest;
using HotelManagement.Application.Models.Hotel;
using HotelManagement.Application.Models.Manager;
using HotelManagement.Application.Models.Reservation;
using HotelManagement.Application.Models.Review;
using HotelManagement.Application.Models.Room;
using HotelManagement.Domain.Entities;
using Mapster;

namespace HotelManagement.Application.Mapping
{
    public class MappingConfig : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<HotelForCreatingDto, Hotel>()
                .Ignore(dest => dest.HotelImages);
            config.NewConfig<Hotel, HotelForGettingDto>();
            config.NewConfig<HotelForUpdatingDto, Hotel>()
                .IgnoreNullValues(true)
                .Ignore(dest => dest.HotelImages);
            config.NewConfig<Hotel, HotelListForGettingDto>();
            config.NewConfig<Hotel, HotelWithManagerForGettingDto>();
            config.NewConfig<Hotel, HotelForGettingBySearchDto>()
                .Map(dest => dest.CountryName, src => src.Country);

            config.NewConfig<CloudinaryUploadResult, HotelImage>()
                .Map(dest => dest.Url, src => src.Url);
            config.NewConfig<CloudinaryUploadResult, RoomImage>()
                .Map(dest => dest.Url, src => src.Url);
            config.NewConfig<CloudinaryUploadResult, UserPhoto>()
                .Map(dest => dest.Url, src => src.Url);

            config.NewConfig<RoomForCreatingDto, Room>()
                .Ignore(dest => dest.RoomImages);
            config.NewConfig<Room, RoomForGettingDto>();
            config.NewConfig<Room, RoomListForGettingDto>();
            config.NewConfig<RoomForUpdatingDto, Room>()
                .IgnoreNullValues(true)
                .Ignore(dest => dest.RoomImages);

            config.NewConfig<ReservationForCreatingDto, Reservation>();
            config.NewConfig<Reservation, ReservationForGettingDto>()
                .Map(dest => dest.RoomId, src => src.ReservationRooms.Select(rr => rr.RoomId).FirstOrDefault());
            config.NewConfig<Reservation, ReservationListForGettingDto>()
                .Map(dest => dest.RoomId, src => src.ReservationRooms.Select(rr => rr.RoomId).FirstOrDefault());
            config.NewConfig<ReservationForUpdatingDto, Reservation>();

            config.NewConfig<ReviewForCreatingDto, Review>();
            config.NewConfig<Review, ReviewForGettingDto>();
            config.NewConfig<Review, ReviewListForGettingDto>();
            config.NewConfig<ReviewForUpdatingDto, Review>();

            config.NewConfig<RegistrationRequestDto, AppUser>()
                .Map(dest => dest.UserName, src => src.Email)
                .Map(dest => dest.NormalizedUserName, src => src.Email.ToUpper())
                .Map(dest => dest.Email, src => src.Email)
                .Map(dest => dest.NormalizedEmail, src => src.Email.ToUpper())
                .Map(dest => dest.FirstName, src => src.FirstName)
                .Map(dest => dest.LastName, src => src.LastName)
                .Map(dest => dest.PersonalNumber, src => src.PersonalNumber)
                .Map(dest => dest.PhoneNumber, src => src.PhoneNumber);

            config.NewConfig<ManagerForGettingDto, AppUser>();
            config.NewConfig<GuestForGettingDto, AppUser>();
        }
    }
}
