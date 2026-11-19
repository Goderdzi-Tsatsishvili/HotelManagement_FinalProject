
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HotelManagement.Domain.Entities
{
    public class Review
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [ForeignKey(nameof(Guest))]
        public string GuestId { get; set; }

        [ForeignKey(nameof(Hotel))]
        public int? HotelId { get; set; }

        [Column(TypeName = "decimal(2,1)")]
        public decimal Rating { get; set; }
        public string Comment { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        //Navigation
        public AppUser Guest { get; set; }
        public Hotel Hotel { get; set; }
    }
}
