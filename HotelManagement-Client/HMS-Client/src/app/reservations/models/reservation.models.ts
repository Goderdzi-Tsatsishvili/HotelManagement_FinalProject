export interface ReservationForGettingDto {
  id: number;
  checkInDate: string;
  checkOutDate: string;
  status: string;
  roomId: number;
  guestId: string;
}

export interface ReservationForCreatingDto {
  roomId: number;
  checkInDate: string;
  checkOutDate: string;
}

export interface ReservationForUpdatingDto {
  checkInDate: string;
  checkOutDate: string;
}

export interface ReservationQueryParams {
  hotelId?: number;
  roomId?: number;
  date?: string;
  status?: string;
}

export interface PagedResult<T> {
  items?: T[];
  data?: T[];
  totalCount?: number;
  pageNumber?: number;
  pageSize?: number;
  totalPages?: number;
}

export interface PagedRequestDto {
  pageSize?: number;
  pageNumber?: number;
  ascending?: boolean;
  sortBy?: string;
}

export interface CommonResponse<T> {
  message: string;
  isSuccess: boolean;
  httpStatusCode: number;
  result: T;
}
