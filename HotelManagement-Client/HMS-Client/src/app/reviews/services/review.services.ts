import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment.development';
import {
  CommonResponse,
  PagedRequest,
  PagedResult,
  createReview,
  getReview,
  updateReview,
} from '../models/review.models';

@Injectable({
  providedIn: 'root',
})
export class ReviewService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/hotels`;

  createReview(
    roomId: number,
    model: createReview,
  ): Observable<CommonResponse<number>> {

    return this.http.post<CommonResponse<number>>(
      `${this.baseUrl}/reviews/${roomId}/create-review`,
      model
    );
  }

  getReview(
    reviewId: number,
  ): Observable<CommonResponse<getReview>> {

    return this.http.get<CommonResponse<getReview>>(
      `${this.baseUrl}/reviews/${reviewId}`
    );
  }

  getReviews(
    parameters: PagedRequest = {},
  ): Observable<CommonResponse<PagedResult<getReview>>> {
    let params = new HttpParams();

    if (parameters.pageNumber != null) {
      params = params.set('pageNumber', String(parameters.pageNumber));
    }
    if (parameters.pageSize != null) {
      params = params.set('pageSize', String(parameters.pageSize));
    }
    if (parameters.sortBy) {
      params = params.set('sortBy', parameters.sortBy);
    }
    if (parameters.ascending != null) {
      params = params.set('ascending', String(parameters.ascending));
    }

    return this.http.get<CommonResponse<PagedResult<getReview>>>(
      `${this.baseUrl}/reviews/get-all`,
      { params },
    );
  }

  updateReview(
    reviewId: number,
    model: updateReview,
  ): Observable<CommonResponse<number>> {

    return this.http.patch<CommonResponse<number>>(
      `${this.baseUrl}/reviews/${reviewId}/update-review`,
      model
    );
  }

  deleteReview(
    reviewId: number,
  ): Observable<CommonResponse<number>> {

    return this.http.delete<CommonResponse<number>>(
      `${this.baseUrl}/reviews/${reviewId}/delete-review`
    );
  }
}