import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment.development';
import {
  CommonResponse,
  UserForGetting,
  PasswordChangeDto,
} from '../models/settings.models';

@Injectable({
  providedIn: 'root',
})
export class SettingsService {
  private http = inject(HttpClient);
  private authBaseUrl = `${environment.apiUrl}/api`;

  getCurrentUser(): Observable<CommonResponse<UserForGetting> | UserForGetting> {
    return this.http.get<CommonResponse<UserForGetting> | UserForGetting>(`${this.authBaseUrl}/hotels/users/me`);
  }

  requestPasswordResetOtp(email: string): Observable<CommonResponse<unknown> | unknown> {
    return this.http.post<CommonResponse<unknown> | unknown>(
      `${this.authBaseUrl}/auth/forgot-password`,
      JSON.stringify(email.trim()),
    {
      headers: { "Content-Type": "application/json" }
    }
    );
  }

  uploadProfilePhoto(file: File): Observable<CommonResponse<unknown> | unknown> {
  const formData = new FormData();
  formData.append("image", file);
  return this.http.post<CommonResponse<unknown> | unknown>(
    `${this.authBaseUrl}/hotels/users/upload-photo`,
    formData,
  );
}

  changePassword(payload: PasswordChangeDto): Observable<CommonResponse<unknown> | unknown> {
    return this.http.post<CommonResponse<unknown> | unknown>(
      `${this.authBaseUrl}/auth/reset-password`,
      payload,
    );
  }
}
