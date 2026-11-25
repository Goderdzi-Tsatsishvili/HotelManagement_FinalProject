using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using HotelManagement.Application.Models.Cloudinary;
using HotelManagement.Application.Contracts.Service;
using Microsoft.Extensions.Configuration;
using HotelManagement.Application.Contracts.Persistence;
using HotelManagement.Application.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HotelManagement.Application.Services
{
    public class CloudinaryService(IConfiguration config, IHotelImageRepo hotelImageRepo, IRoomImageRepo roomImageRepo) : ICloudinaryService
    {
        private readonly Cloudinary cloudinary = new(
            new Account(
                config["CloudinarySettings:CloudName"],
                config["CloudinarySettings:ApiKey"],
                config["CloudinarySettings:ApiSecret"]
            )
        );

        public async Task<CloudinaryUploadResult?> UploadHotelImageAsync(IFormFile file)
        {
            if (file is null || file.Length == 0)
                throw new BadRequestException("File cannot be null");

            await using var stream = file.OpenReadStream();

            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, stream),
                Folder = "HotelManagement/Hotel_Images",
                UseFilename = true,
                UniqueFilename = true
            };

            var uploadResult = await cloudinary.UploadAsync(uploadParams);

            if (uploadResult.Error is not null)
                throw new BadRequestException("There was an error while uploading the image");

            return new CloudinaryUploadResult(uploadResult.SecureUrl.ToString(), uploadResult.PublicId);
        }

        public async Task<List<CloudinaryUploadResult>> UploadHotelImagesAsync(IEnumerable<IFormFile> files)
        {
            var validFiles = files?.Where(f => f is { Length: > 0 }).ToList();
            if (validFiles is null || validFiles.Count == 0)
                throw new BadRequestException("Images are not valid");

            var uploadTasks = validFiles.Select(UploadHotelImageAsync);
            var results = await Task.WhenAll(uploadTasks);

            return results.Where(r => r is not null).Select(r => r!).ToList();
        }

        public async Task<CloudinaryUploadResult?> UploadRoomImageAsync(IFormFile file)
        {
            if (file is null || file.Length == 0)
                throw new BadRequestException("File cannot be null");

            await using var stream = file.OpenReadStream();

            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, stream),
                Folder = "HotelManagement/Room_Images",
                UseFilename = true,
                UniqueFilename = true
            };

            var uploadResult = await cloudinary.UploadAsync(uploadParams);

            if (uploadResult.Error is not null)
                throw new BadRequestException("There was an error while uploading the image");

            return new CloudinaryUploadResult(uploadResult.SecureUrl.ToString(), uploadResult.PublicId);
        }

        public async Task<List<CloudinaryUploadResult>> UploadRoomImagesAsync(IEnumerable<IFormFile> files)
        {
            var validFiles = files?.Where(f => f is { Length: > 0 }).ToList();
            if (validFiles is null || validFiles.Count == 0)
                throw new BadRequestException("Images are not valid");

            var uploadTasks = validFiles.Select(UploadRoomImageAsync);
            var results = await Task.WhenAll(uploadTasks);

            return results.Where(r => r is not null).Select(r => r!).ToList();
        }

        public async Task<CloudinaryUploadResult> UploadUserPhotoAsync(IFormFile file)
        {
            if (file is null || file.Length == 0) throw new BadRequestException("File cannot be null");

            await using var stream = file.OpenReadStream();

            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, stream),
                Folder = "HotelManagement/User_Photos",
                UseFilename = true,
                UniqueFilename = true
            };

            var uploadResult = await cloudinary.UploadAsync(uploadParams);

            if (uploadResult.Error is not null) throw new BadRequestException("There was an error while uploading the image");

            return new CloudinaryUploadResult(uploadResult.SecureUrl.ToString(), uploadResult.PublicId);
        }

        public async Task<bool> DeleteHotelImageAsync(int imageId)
        {
            var image = await hotelImageRepo.GetAsync(
                filter: hi => hi.Id == imageId);

            if (image is null)
                throw new NotFoundException($"Image with the Id {imageId} not found");

            var deleteParams = new DeletionParams(image.PublicId);
            var result = await cloudinary.DestroyAsync(deleteParams);

            hotelImageRepo.Remove(image);

            return result.Result == "ok";
        }

        public async Task<bool> DeleteRoomImageAsync(int imageId)
        {
            var image = await roomImageRepo.GetAsync(
                filter: ri => ri.Id == imageId);

            if (image is null) 
                throw new NotFoundException($"Image with the Id {imageId} not found");

            var deleteParams = new DeletionParams(image.PublicId);
            var result = await cloudinary.DestroyAsync(deleteParams);

            roomImageRepo.Remove(image);

            return result.Result == "ok";
        }
    }
}
