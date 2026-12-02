export interface CommonResponse<T = unknown> {
  message: string;
  isSuccess: boolean;
  httpStatusCode: number;
  result: T;
}

export interface PagedRequestDto {
  pageNumber?: number;
  pageSize?: number;
  ascending?: boolean;
  sortBy?: string;
}

export interface CreateHotelDto {
  name: string;
  country: string;
  city: string;
  address: string;
  rating: number;
  description?: string;
  hotelImages?: File[];
  mainImageIndex?: number | null;
}

export interface UpdateHotelDto {
  name?: string;
  country?: string;
  city?: string;
  address?: string;
  rating?: number;
  description?: string;
  hotelImages?: File[];
  isMainHotelImage?: boolean;
}

export interface HotelForGettingBySearchDto {
  country?: string;
  city?: string;
  minRating?: number;
  rating?: number;
}

export interface HotelListForGettingDto {
  id: number;
  name: string;
  rating?: number;
  description: string;
  city: string;
  country: string;
  hotelImages?: File[];
  managers?: HotelManagerDto[];
}

export interface HotelImageDto {
  id: number;
  url: string;
  publicId?: string;
  isMain?: boolean;
}

export interface HotelManagerDto {
  id: string | number;
  firstName?: string;
  lastName?: string;
  hotelId?: number;
  userPhotos?: HotelImageDto[];
  phoneNumber?: string;
  personalNumber?: string;
}

export interface HotelDto {
  id: number;
  name: string;
  description: string;
  city: string;
  country: string;
  address: string;
  rating?: number;
  hotelImages?: HotelImageDto[];
  managers?: HotelManagerDto[];
}

export interface PagedResult<T> {
  items?: T[];
  data?: T[];
  totalCount?: number;
  pageNumber?: number;
  pageSize?: number;
  totalPages?: number;
}
