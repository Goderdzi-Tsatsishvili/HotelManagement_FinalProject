
using HotelManagement.Application.Models.Cloudinary;
using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Models.Room
{
    public class RoomForCreatingDto
    {
        public string Name { get; set; }
        public decimal Price { get; set; }
        public List<CloudinaryUploadRequest> RoomImages { get; set; }
    }
}
