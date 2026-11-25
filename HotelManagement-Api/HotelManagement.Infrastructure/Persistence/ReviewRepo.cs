
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Domain.Entities;
using HotelManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HotelManagement.Infrastructure.Persistence
{
    public class ReviewRepo : RepositoryBase<Review, DbContext>, IReviewRepo
    {
        public ReviewRepo(AppDbContext options) : base(options)
        {

        }
    }
   
}
