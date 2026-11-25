
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Domain.Entities;
using HotelManagement.Infrastructure.Data;

namespace HotelManagement.Infrastructure.Persistence
{
    public class UserPhotoRepo : RepositoryBase<UserPhoto, AppDbContext>, IUserPhotoRepo
    {
        public UserPhotoRepo(AppDbContext options) : base(options)
        {
            
        }
    }
}
