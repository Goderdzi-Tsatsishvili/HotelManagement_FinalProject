import { Injectable, inject, signal, computed } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { Observable, tap, catchError, finalize, of } from 'rxjs';
import { environment } from '../../../environments/environment.development';
import { HotelDto } from '../../hotels/models/hotel.models';
import {
  CommonResponse,
  LoginRequest,
  RegisterRequest,
  EmailConfirmationRequest,
  PasswordResetRequest,
} from '../models/auth.models';

@Injectable({
  providedIn: 'root',
})
export class AuthService {
  private http = inject(HttpClient);
  private apiUrl = `${environment.apiUrl}/api/auth`;
  private router = inject(Router);

  private readonly ACCESS_TOKEN_KEY = 'access_token';

  private readonly rolesSignal = signal<string[]>([]);
  readonly roles = this.rolesSignal.asReadonly();

  private readonly userIdSignal = signal<string | null>(null);
  readonly userId = this.userIdSignal.asReadonly();

  private readonly _isAuthenticated = signal<boolean>(false);
  readonly isAuthenticated = this._isAuthenticated.asReadonly();

  readonly isAdmin = computed(() =>
    this.rolesSignal().some((role) => role.toLowerCase() === 'admin'),
  );

  readonly isManager = computed(() =>
    this.rolesSignal().some((role) => role.toLowerCase() === 'manager'),
  );

  constructor() {
    this.checkIsAuthenticated();
  }

  canEditHotelAndRoom(hotel: HotelDto | null | undefined): boolean {
    if (!hotel) {
      return false;
    }

    if (this.isAdmin()) {
      return true;
    }

    if (!this.isManager()) {
      return false;
    }

    const currentUserId = this.userIdSignal() ?? this.extractUserIdFromToken(this.getAccessToken());
    if (!currentUserId) {
      return false;
    }

    const normalizedUserId = currentUserId.trim().toLowerCase();

    if (Array.isArray(hotel.managers)) {
      return hotel.managers.some(
        (mgr) =>
          mgr?.id !== undefined &&
          mgr?.id !== null &&
          String(mgr.id).trim().toLowerCase() === normalizedUserId,
      );
    }

    return false;
  }

  syncRolesFromToken(token: string | null = this.getAccessToken()): void {
    this.rolesSignal.set(this.extractRolesFromToken(token));
    this.userIdSignal.set(this.extractUserIdFromToken(token));
  }

  registerGuest(data: RegisterRequest): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(`${this.apiUrl}/register`, data, {
      withCredentials: true,
    });
  }

  registerAdmin(data: RegisterRequest): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(`${this.apiUrl}/register-admin`, data, {
      withCredentials: true,
    });
  }

  registerManager(hotelId: number, data: RegisterRequest): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(`${this.apiUrl}/${hotelId}/add-manager`, data, {
      withCredentials: true,
    });
  }

  login(credentials: LoginRequest): Observable<CommonResponse<string>> {
    return this.http
      .post<CommonResponse<string>>(`${this.apiUrl}/login`, credentials, { withCredentials: true })
      .pipe(
        tap((resp) => {
          if (resp.isSuccess && resp.result) {
            this.saveAccessToken(resp.result);
          }
        }),
      );
  }

  logout(): Observable<unknown> {
    return this.http.post(`${this.apiUrl}/logout`, {}, { withCredentials: true }).pipe(
      catchError(() => of(null)),
      finalize(() => {
        this.clearTokensAndUserState();
        void this.router.navigate(['/dashboard']);
      }),
    );
  }

  refreshToken(): Observable<CommonResponse<string>> {
    return this.http
      .post<CommonResponse<string>>(`${this.apiUrl}/refresh-token`, {}, { withCredentials: true })
      .pipe(
        tap((resp) => {
          if (resp.isSuccess && resp.result) {
            this.saveAccessToken(resp.result);
          }
        }),
      );
  }

  revokeToken(): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(
      `${this.apiUrl}/revoke-token`,
      {},
      { withCredentials: true },
    );
  }

  requestEmailConfirmation(email: string): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(
      `${this.apiUrl}/request-email-confirm`,
      JSON.stringify(email),
      {
        headers: { 'Content-Type': 'application/json' },
        withCredentials: true,
      },
    );
  }

  confirmEmail(model: EmailConfirmationRequest): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(`${this.apiUrl}/confirm-email`, model, {
      withCredentials: true,
    });
  }

  requestPasswordReset(email: string): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(`${this.apiUrl}/forgot-password`, JSON.stringify(email), {
      headers: { 'Content-Type': 'application/json' },
      withCredentials: true,
    });
  }

  resetPassword(model: PasswordResetRequest): Observable<CommonResponse> {
    return this.http.post<CommonResponse>(`${this.apiUrl}/reset-password`, model, {
      withCredentials: true,
    });
  }

  // --- Token Helpers ---

  getAccessToken(): string | null {
    const raw = localStorage.getItem(this.ACCESS_TOKEN_KEY);
    if (!raw) {
      return null;
    }

    const trimmed = raw.trim();
    if (!trimmed || trimmed === 'null' || trimmed === 'undefined') {
      return null;
    }

    return trimmed;
  }

  hasStoredAccessToken(): boolean {
    const token = this.getAccessToken();
    if (!token) {
      return false;
    }

    const payload = this.decodeJwtPayload(token);
    if (!payload) {
      return false;
    }

    const exp = payload['exp'];
    if (typeof exp === 'number') {
      const nowSeconds = Math.floor(Date.now() / 1000);
      if (exp <= nowSeconds) {
        return false;
      }
    }

    return true;
  }

  checkIsAuthenticated(): boolean {
    const valid = this.hasStoredAccessToken();
    if (!valid) {
      localStorage.removeItem(this.ACCESS_TOKEN_KEY);
      this._isAuthenticated.set(false);
      this.syncRolesFromToken(null);
      return false;
    }

    const token = this.getAccessToken();
    this._isAuthenticated.set(true);
    this.syncRolesFromToken(token);
    return true;
  }

  private saveAccessToken(accessToken: string): void {
    localStorage.setItem(this.ACCESS_TOKEN_KEY, accessToken);
    this.checkIsAuthenticated();
  }

  private clearTokensAndUserState(): void {
    localStorage.removeItem(this.ACCESS_TOKEN_KEY);
    localStorage.removeItem('pending_confirmation_email');
    this._isAuthenticated.set(false);
    this.syncRolesFromToken(null);
  }

  private extractUserIdFromToken(token: string | null): string | null {
    if (!token) {
      return null;
    }

    const payload = this.decodeJwtPayload(token);
    if (!payload) {
      return null;
    }

    const rawId =
      payload['sub'] ??
      payload['nameid'] ??
      payload['userId'] ??
      payload['id'] ??
      payload['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier'];

    if (typeof rawId === 'string' || typeof rawId === 'number') {
      const normalized = String(rawId).trim();
      return normalized.length > 0 ? normalized : null;
    }

    return null;
  }

  private extractRolesFromToken(token: string | null): string[] {
    if (!token) {
      return [];
    }

    const payload = this.decodeJwtPayload(token);
    if (!payload) {
      return [];
    }

    const rawRole =
      payload['role'] ??
      payload['roles'] ??
      payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];

    if (Array.isArray(rawRole)) {
      return rawRole.filter((r): r is string => typeof r === 'string');
    }

    if (typeof rawRole === 'string' && rawRole.trim() !== '') {
      return [rawRole.trim()];
    }

    return [];
  }

  private decodeJwtPayload(token: string): Record<string, unknown> | null {
    try {
      const parts = token.split('.');
      if (parts.length !== 3) {
        return null;
      }

      const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
      const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
      const json = atob(padded);

      return JSON.parse(json) as Record<string, unknown>;
    } catch {
      return null;
    }
  }
}
