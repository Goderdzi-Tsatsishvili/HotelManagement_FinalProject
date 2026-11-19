

using HotelManagement.Application.Models.Cloudinary;

namespace HotelManagement.Application.Models.Hotel
{
    public class HotelForUpdatingDto
    {
        public string? Name { get; set; }
        public string? Address { get; set; }
        public decimal? Rating { get; set; }
        public List<CloudinaryUploadRequest>? HotelImages { get; set; }
    }
}
