import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment.development';
import {
  CommonResponse,
  HotelDto,
  CreateHotelDto,
  HotelForGettingBySearchDto,
  PagedRequestDto,
  PagedResult,
} from '../models/hotel.models';

@Injectable({
  providedIn: 'root',
})
export class HotelService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/api/hotels`;

  createHotel(
    payload: CreateHotelDto | FormData | Record<string, unknown>,
  ): Observable<CommonResponse<HotelDto | null>> {
    const formData =
      payload instanceof FormData ? payload : this.toHotelFormData(payload as CreateHotelDto);

    return this.http.post<CommonResponse<HotelDto | null>>(
      `${this.baseUrl}/create-hotel`,
      formData,
      {
        withCredentials: true,
      },
    );
  }

  private toHotelFormData(dto: CreateHotelDto): FormData {
    const formData = new FormData();

    formData.append('Name', dto.name);
    formData.append('Description', dto.description ?? '');
    formData.append('Rating', String(dto.rating));
    formData.append('Country', dto.country);
    formData.append('City', dto.city);
    formData.append('Address', dto.address);

    const files = dto.hotelImages ?? [];
    const mainIdx =
      dto.mainImageIndex !== null &&
      dto.mainImageIndex !== undefined &&
      dto.mainImageIndex >= 0 &&
      dto.mainImageIndex < files.length
        ? dto.mainImageIndex
        : null;

    const orderedFiles =
      mainIdx !== null ? [files[mainIdx], ...files.filter((_, i) => i !== mainIdx)] : files;

    formData.append('IsMainHotelImage', String(mainIdx !== null && orderedFiles.length > 0));

    for (const file of orderedFiles) {
      formData.append('HotelImages', file, file.name);
    }

    return formData;
  }

  getHotel(hotelId: number): Observable<CommonResponse<HotelDto>> {
    return this.http.get<CommonResponse<HotelDto>>(`${this.baseUrl}/get/${hotelId}`);
  }

  getAllHotels(
    paging: PagedRequestDto = {},
  ): Observable<CommonResponse<PagedResult<HotelDto> | HotelDto[]>> {
    const params = this.buildParams(paging as Record<string, unknown>);
    return this.http.get<CommonResponse<PagedResult<HotelDto> | HotelDto[]>>(
      `${this.baseUrl}/get-all`,
      { params },
    );
  }

  searchHotels(
    searchParams: HotelForGettingBySearchDto = {},
    paging: PagedRequestDto = {},
  ): Observable<CommonResponse<PagedResult<HotelDto> | HotelDto[]>> {
    const params = this.buildParams({
      ...(searchParams as Record<string, unknown>),
      ...(paging as Record<string, unknown>),
    });
    return this.http.get<CommonResponse<PagedResult<HotelDto> | HotelDto[]>>(
      `${this.baseUrl}/search`,
      { params },
    );
  }

  updateHotel(
    hotelId: number,
    formData: FormData,
    imageIds?: Array<string | number> | null,
  ): Observable<unknown> {
    let params = new HttpParams();

    for (const id of imageIds ?? []) {
      if (id !== null && id !== undefined && id !== '') {
        params = params.append('imageIds', String(id));
      }
    }

    return this.http.patch(`${this.baseUrl}/update-hotel/${hotelId}`, formData, {
      params,
    });
  }

  deleteHotel(hotelId: number): Observable<CommonResponse<unknown>> {
    return this.http.delete<CommonResponse<unknown>>(`${this.baseUrl}/delete-hotel/${hotelId}`);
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
