
using HotelManagement.Application.Models.Cloudinary;
using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Models.Room
{
    public class RoomForGettingDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public decimal Price { get; set; }
        public List<ImageDto> RoomImages { get; set; }
        public int HotelId { get; set; }
    }
}
