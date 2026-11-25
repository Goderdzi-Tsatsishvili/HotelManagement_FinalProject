
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class RoomImage
    {
        [Key]
        [Required]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public string Url { get; set; }
        public string PublicId { get; set; }

        [ForeignKey(nameof(Room))]
        public int RoomId { get; set; }
        public bool IsMain { get; set; }

        //Navigation
        public Room Room { get; set; } = null!;
    }
}
