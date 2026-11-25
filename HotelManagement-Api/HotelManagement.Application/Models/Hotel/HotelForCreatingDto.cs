

using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Models.Hotel
{
    public class HotelForCreatingDto
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public decimal Rating { get; set; }
        public string Country { get; set; }
        public string City { get; set; }
        public string Address { get; set; }
        public List<IFormFile>? HotelImages { get; set; }
        public bool IsMainHotelImage { get; set; } = false;
    }
}
