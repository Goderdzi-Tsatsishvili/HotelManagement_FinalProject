
using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Models.Cloudinary
{
    public class CloudinaryUploadRequest
    {
        public IFormFile File { get; set; } = null!;
        public bool IsMain { get; set; }
    }
}
