
using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HotelManagement.Application.Contracts.Persistence
{
    public interface IUserPhotoRepo : IRepositoryBase<UserPhoto, DbContext>
    {
    }
}
