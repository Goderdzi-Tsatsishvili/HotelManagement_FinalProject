
using HotelManagement.Application.Models.Cloudinary;
using HotelManagement.Application.Models.Manager;

namespace HotelManagement.Application.Models.Hotel
{
    public class HotelForGettingDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public decimal Rating { get; set; }
        public string Country { get; set; }
        public string City { get; set; }
        public string Address { get; set; }
        public List<ImageDto> HotelImages { get; set; }
        public List<ManagerForGettingDto> Managers { get; set; } = new List<ManagerForGettingDto>();
    }
}
