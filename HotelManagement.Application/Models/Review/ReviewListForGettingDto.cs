
namespace HotelManagement.Application.Models.Review
{
    public class ReviewListForGettingDto
    {
        public int Id { get; set; }
        public string GuestId { get; set; }
        public int HotelId { get; set; }
        public decimal Rating { get; set; }
        public string Comment { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
