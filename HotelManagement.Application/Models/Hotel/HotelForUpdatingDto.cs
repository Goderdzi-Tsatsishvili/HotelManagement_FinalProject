

using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Models.Hotel
{
    public class HotelForUpdatingDto
    {
        public string? Name { get; set; }
        public string? Address { get; set; }
        public decimal? Rating { get; set; }
        public ICollection<IFormFile>? HotelImages { get; set; }
    }
}
