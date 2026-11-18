
namespace HotelManagement.Application.Models.Reservation
{
    public class ReservationForGettingBySearchDto
    {
        public int? HotelId { get; set; }
        public int? RoomId { get; set; }
        public bool? IsActive { get; set; }
        public DateTime? Date { get; set; }
    }
}
