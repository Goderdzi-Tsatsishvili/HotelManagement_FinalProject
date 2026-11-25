
using HotelManagement.Application.Models.Cloudinary;

namespace HotelManagement.Application.Models.Room
{
    public class RoomListForGettingDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public decimal Price { get; set; }
        public List<ImageDto> RoomImages { get; set; }
        public int HotelId { get; set; }
    }
}
