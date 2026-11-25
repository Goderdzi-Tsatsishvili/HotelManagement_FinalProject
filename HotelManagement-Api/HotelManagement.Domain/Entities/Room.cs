
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class Room
    {
        [Key]
        [Required]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [ForeignKey(nameof(RoomHotel))]
        public int HotelId { get; set; }
        
        //Navigation Properties
        public Hotel RoomHotel { get; set; }
        public ICollection<RoomImage>? RoomImages { get; set; } = new List<RoomImage>();
        public ICollection<ReservationRoom> ReservationRooms { get; set; }
    }
}
