
using HotelManagement.Application.Models.Cloudinary;

namespace HotelManagement.Application.Models.Hotel
{
    public class HotelListForGettingDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public decimal Rating { get; set; }
        public string Country { get; set; }
        public string City { get; set; }
        public string Address { get; set; }
        public List<ImageDto> HotelImages { get; set; }
    }
}
