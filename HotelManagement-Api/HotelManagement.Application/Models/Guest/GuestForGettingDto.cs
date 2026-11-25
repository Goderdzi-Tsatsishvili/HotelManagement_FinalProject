
using HotelManagement.Application.Models.Cloudinary;

namespace HotelManagement.Application.Models.Guest
{
    public class GuestForGettingDto
    {
        public string Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string PersonalNumber { get; set; }
        public string PhoneNumber { get; set; }
        public List<ImageDto> UserPhotos { get; set; }
    }
}
