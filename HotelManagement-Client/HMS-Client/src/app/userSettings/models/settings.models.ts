export interface CommonResponse<T> {
  message: string;
  isSuccess: boolean;
  httpStatusCode: number;
  result: T;
}

export interface PasswordChangeDto {
    email: string;
    newPassword: string;
    otp: string;
}

export interface ImageDto {
  id: number;
  url: string;
  publicId: string;
  isMain: boolean;
}

export interface UserForGetting {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  personalNumber: string;
  phoneNumber: string;
  userPhotos: ImageDto[];
}
