using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Domain.Entities;
using HotelManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HotelManagement.Infrastructure.Persistence
{
    public class RoomImageRepo : RepositoryBase<RoomImage, DbContext>, IRoomImageRepo
    {
        public RoomImageRepo(AppDbContext options) : base(options)
        {
            
        }
    }
}
