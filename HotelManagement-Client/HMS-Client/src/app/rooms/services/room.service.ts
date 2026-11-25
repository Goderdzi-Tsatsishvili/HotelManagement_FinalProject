import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment.development';
import {
  RoomDto,
  RoomPagedRequest,
  RoomPagedResult,
  CommonResponse,
  CreateRoomDto,
  RoomSearchParams,
} from '../models/room.models';

@Injectable({
  providedIn: 'root',
})
export class RoomService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/api/hotels`;

  createRoom(
    hotelId: number | string,
    payload: CreateRoomDto | FormData | Record<string, unknown>,
  ): Observable<CommonResponse<RoomDto | null>> {
    const formData =
      payload instanceof FormData ? payload : this.toRoomFormData(payload as CreateRoomDto);

    return this.http.post<CommonResponse<RoomDto | null>>(
      `${this.baseUrl}/${hotelId}/rooms/create-new-room`,
      formData,
      { withCredentials: true },
    );
  }

  searchRooms(
    hotelId: number | string,
    searchParams: RoomSearchParams = {},
    paging?: RoomPagedRequest,
  ): Observable<CommonResponse<RoomPagedResult<RoomDto>> | RoomDto[]> {
    const params = this.buildParams({
      ...(searchParams as Record<string, unknown>),
      ...(paging as Record<string, unknown>),
    });

    return this.http.get<CommonResponse<RoomPagedResult<RoomDto>> | RoomDto[]>(
      `${this.baseUrl}/${hotelId}/rooms/get-by-price`,
      { params },
    );
  }

  getRoomsByHotel(
    hotelId: number | string,
    query?: RoomPagedRequest,
  ): Observable<CommonResponse<RoomPagedResult<RoomDto>> | RoomDto[]> {
    let params = new HttpParams();

    if (query?.pageNumber !== undefined) {
      params = params.set('pageNumber', String(query.pageNumber));
    }
    if (query?.pageSize !== undefined) {
      params = params.set('pageSize', String(query.pageSize));
    }
    if (query?.maxPrice !== undefined && query.maxPrice !== null) {
      params = params.set('maxPrice', String(query.maxPrice));
    }
    if (query?.date) {
      params = params.set('date', query.date);
    }

    return this.http.get<CommonResponse<RoomPagedResult<RoomDto>> | RoomDto[]>(
      `${this.baseUrl}/${hotelId}/rooms/get-all-of-hotel`,
      {
        params,
      },
    );
  }

  deleteRoom(roomId: number, hotelId: number): Observable<CommonResponse<unknown>> {
    return this.http.delete<CommonResponse<unknown>>(
      `${this.baseUrl}/${hotelId}/rooms/${roomId}/delete-room`,
    );
  }

  updateRoom(
    hotelId: number | string,
    roomId: number | string,
    formData: CreateRoomDto | FormData | Record<string, unknown>,
    imageIds?: Array<string | number> | null,
  ): Observable<unknown> {
    let params = new HttpParams();

    for (const id of imageIds ?? []) {
      if (id !== null && id !== undefined && id !== '') {
        params = params.append('imageIds', String(id));
      }
    }

    return this.http.patch(`${this.baseUrl}/${hotelId}/rooms/${roomId}/update-room`, formData, {
      params,
    });
  }

  getRoomById(hotelId: number | string, roomId: number | string): Observable<RoomDto> {
    return this.http.get<RoomDto>(`${environment.apiUrl}/api/hotels/${hotelId}/rooms/${roomId}`);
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

  private toRoomFormData(dto: CreateRoomDto): FormData {
    const formData = new FormData();

    formData.append('Name', dto.name);
    formData.append('Description', dto.description ?? '');
    formData.append('Price', String(dto.price));

    const files = dto.roomImages ?? [];
    const mainIdx =
      dto.mainImageIndex !== null &&
      dto.mainImageIndex !== undefined &&
      dto.mainImageIndex >= 0 &&
      dto.mainImageIndex < files.length
        ? dto.mainImageIndex
        : null;

    const orderedFiles =
      mainIdx !== null ? [files[mainIdx], ...files.filter((_, i) => i !== mainIdx)] : files;

    formData.append('IsMainRoomImage', String(mainIdx !== null && orderedFiles.length > 0));

    for (const file of orderedFiles) {
      formData.append('RoomImages', file, file.name);
    }

    return formData;
  }
}
