
using HotelManagement.Application.Models.Cloudinary;
using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Contracts.Service
{
    public interface ICloudinaryService
    {
        Task<CloudinaryUploadResult> UploadHotelImageAsync(IFormFile image);
        Task<List<CloudinaryUploadResult>> UploadHotelImagesAsync(IEnumerable<IFormFile> images);
        Task<CloudinaryUploadResult> UploadRoomImageAsync(IFormFile image);
        Task<List<CloudinaryUploadResult>> UploadRoomImagesAsync(IEnumerable<IFormFile> images);
        Task<bool> DeleteHotelImageAsync(int imageId);
        Task<bool> DeleteRoomImageAsync(int imageId);
    }
}
