
namespace HotelManagement.Application.Models.Common
{
    public record PagedRequestDto
    {
        public int PageSize { get; set; } = 10;
        public int PageNumber { get; set; } = 1;
        public string SortBy { get; set; } = "name";
        public bool Ascending { get; set; } = true;
    }
}
