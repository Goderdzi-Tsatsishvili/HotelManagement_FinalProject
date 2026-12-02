export interface CommonResponse<T> {
  message: string;
  isSuccess: boolean;
  httpStatusCode: number;
  result: T;
}

export interface RoomImageDto {
  id: number | string;
  url: string;
  publicId?: string;
  isMain?: boolean;
}

export interface RoomDto {
  id: number | string;
  name: string;
  price: number;
  description: string;
  hotelId: number | string;
  roomImages?: RoomImageDto[];
}

export interface CreateRoomDto {
  name: string;
  price: number;
  description?: string;
  roomImages?: File[];
  mainImageIndex?: number | null;
}

export interface UpdateRoomDto {
  name?: string;
  mainImageIndex?: string | number | null;
  price?: number;
  roomImages?: File[];
  description?: string;
}

export interface RoomSearchParams {
  minPrice?: number;
  maxPrice?: number;
  date?: string;
}

export interface RoomPagedResult<T> {
  items: T[];
  data?: T[];
  pageSize: number;
  pageNumber: number;
  totalPages: number;
  totalCount: number;
}

export interface RoomPagedRequest {
  pageNumber?: number;
  pageSize?: number;
  maxPrice?: number | null;
  date?: string;
}