using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Domain.Entities;
using HotelManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HotelManagement.Infrastructure.Persistence
{
    public class HotelImageRepo : RepositoryBase<HotelImage, DbContext>, IHotelImageRepo
    {
        public HotelImageRepo(AppDbContext options) : base(options)
        {
            
        }
    }
}
