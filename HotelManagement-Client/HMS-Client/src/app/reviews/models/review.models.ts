export interface createReview {
    comment: string;
    rating: number;
}

export interface getReview {
    id: number;
    guestId: string;
    roomId: number;
    rating: number;
    comment: string;
    createdAt: string;
}

export interface updateReview {
    comment: string;
    rating: number;
}

export interface PagedResult<T> {
  items?: T[];
  data?: T[];
  totalCount?: number;
  pageNumber?: number;
  pageSize?: number;
  totalPages?: number;
}

export interface PagedRequest {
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