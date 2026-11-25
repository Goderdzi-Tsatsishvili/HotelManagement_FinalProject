
namespace HotelManagement.Application.Models.Cloudinary
{
    public class ImageDto
    {
        public int Id { get; set; }
        public string Url { get; set; }
        public string PublicId { get; set; }
        public bool IsMain { get; set; }
    }
}
