
using HotelManagement.Application.Models.Cloudinary;

namespace HotelManagement.Application.Models.Room
{
    public class RoomForUpdatingDto
    {
        public string? Name { get; set; }
        public decimal? Price { get; set; }
        public List<CloudinaryUploadRequest>? RoomImages { get; set; }
    }
}
