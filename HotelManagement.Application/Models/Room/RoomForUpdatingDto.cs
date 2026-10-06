
using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Models.Room
{
    public class RoomForUpdatingDto
    {
        public string? Name { get; set; }
        public decimal? Price { get; set; }
        public ICollection<IFormFile>? RoomImages { get; set; }
    }
}
