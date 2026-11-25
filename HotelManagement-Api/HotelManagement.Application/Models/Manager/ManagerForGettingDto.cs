
using HotelManagement.Application.Models.Cloudinary;

namespace HotelManagement.Application.Models.Manager
{
    public class ManagerForGettingDto
    {
        public string Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string PersonalNumber { get; set; }
        public string PhoneNumber { get; set; }
        public int? HotelId { get; set; }
        public List<ImageDto> UserPhotos { get; set; }
    }
}
