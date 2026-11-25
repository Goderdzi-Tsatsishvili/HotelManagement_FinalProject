using HotelManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace HotelManagement.Application.Contracts.Persistence
{
    public interface IHotelImageRepo : IRepositoryBase<HotelImage, DbContext>
    {
    }
}
