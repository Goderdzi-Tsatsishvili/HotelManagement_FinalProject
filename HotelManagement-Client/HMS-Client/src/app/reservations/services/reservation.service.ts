import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment.development';
import {
  CommonResponse,
  ReservationForCreatingDto,
  ReservationForGettingDto,
  PagedRequestDto,
  ReservationQueryParams,
  PagedResult,
  ReservationForUpdatingDto,
} from '../models/reservation.models';

@Injectable({
  providedIn: 'root',
})
export class ReservationService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/api/hotels`;

  createReservation(
    hotelId: number | null,
    payload: ReservationForCreatingDto,
  ): Observable<CommonResponse<ReservationForGettingDto>> {
    return this.http.post<CommonResponse<ReservationForGettingDto>>(
      `${this.baseUrl}/${hotelId}/reservations/create-reservation`,
      payload,
    );
  }

  getReservationsBySearch(
    pagedRequest: PagedRequestDto = {},
    query: ReservationQueryParams = {},
  ): Observable<CommonResponse<PagedResult<ReservationForGettingDto>>> {
    const params = this.buildParams({
        ...(query as Record<string, unknown>),
        ...(pagedRequest as Record<string, unknown>)
    });
    return this.http.get<CommonResponse<PagedResult<ReservationForGettingDto>>>(
      `${this.baseUrl}/reservations/search`,
      { params },
    );
  }

  getReservationsOfGuest(
    pagedRequest: PagedRequestDto = {},
  ): Observable<CommonResponse<PagedResult<ReservationForGettingDto>>> {
    const params = this.buildParams({
      ...(pagedRequest as Record<string, unknown>),
    });

    return this.http.get<CommonResponse<PagedResult<ReservationForGettingDto>>>(
      `${this.baseUrl}/reservations/get-all-of-guest`,
      { params },
    );
  }

  getReservationById(
    reservationId: number | string,
  ): Observable<CommonResponse<ReservationForGettingDto>> {
    return this.http.get<CommonResponse<ReservationForGettingDto>>(
      `${this.baseUrl}/reservations/${reservationId}`,
    );
  }

  getAllReservationsOfHotel(
    hotelId: number,
    pagedRequest: PagedRequestDto = {}
  ): Observable<CommonResponse<PagedResult<ReservationForGettingDto>>> {
    const params = this.buildParams({
        ...(pagedRequest as Record<string, unknown>)
    });

    return this.http.get<CommonResponse<PagedResult<ReservationForGettingDto>>>(
        `${this.baseUrl}/${hotelId}/reservations/get-all-of-hotel`, { params }
    );
  }

  updateReservation(
    reservationId: number,
    updateDto: ReservationForUpdatingDto,
  ): Observable<CommonResponse<ReservationForGettingDto>>{
    return this.http.patch<CommonResponse<ReservationForGettingDto>>(
        `${this.baseUrl}/reservations/${reservationId}/update`, updateDto
    );
  }

  cancelReservation(
    reservationId: number | string,
  ): Observable<CommonResponse<unknown>> {
    return this.http.delete<CommonResponse<unknown>>(
      `${this.baseUrl}/reservations/${reservationId}/delete`,
    );
  }

  private buildParams(values: Record<string, unknown>): HttpParams {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(values)) {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value));
      }
    }
    return params;
  }
}
