import {
  HttpClient,
  HttpErrorResponse,
  HttpEvent,
  HttpHandlerFn,
  HttpInterceptorFn,
  HttpRequest,
} from "@angular/common/http";
import { inject } from "@angular/core";
import {
  BehaviorSubject,
  Observable,
  catchError,
  filter,
  switchMap,
  take,
  throwError,
} from "rxjs";
import { environment } from "../../environments/environment.development";
import { AuthService } from "../auth/services/auth.service";

let isRefreshing = false;
const refreshTokenSubject = new BehaviorSubject<string | null>(null);

function attachBearerToken(
  req: HttpRequest<unknown>,
  token: string,
): HttpRequest<unknown> {
  return req.clone({
    setHeaders: {
      Authorization: `Bearer ${token}`,
    },
  });
}

function triggerRefresh(
  http: HttpClient,
  authService: AuthService,
): Observable<unknown> {
  const svc = authService as unknown as Record<string, unknown>;
  if (typeof svc["refreshToken"] === "function") {
    return (svc["refreshToken"] as () => Observable<unknown>)();
  }

  return http.post(
    `${environment.apiUrl}/api/auth/refresh-token`,
    {},
    { withCredentials: true },
  );
}

function extractAccessToken(
  refreshResult: unknown,
  authService: AuthService,
): string | null {
  const resObj = refreshResult as Record<string, unknown> | null;
  const inner = (resObj?.["result"] ?? resObj?.["data"] ?? resObj) as
    | Record<string, unknown>
    | string
    | null;

  if (typeof inner === "string" && inner.trim() !== "") {
    return inner;
  }

  if (inner && typeof inner === "object") {
    const candidate =
      (inner["accessToken"] as string | undefined) ??
      (inner["token"] as string | undefined);
    if (candidate && candidate.trim() !== "") {
      return candidate;
    }
  }

  return authService.getAccessToken?.() ?? null;
}

function handle401Error(
  req: HttpRequest<unknown>,
  next: HttpHandlerFn,
  http: HttpClient,
  authService: AuthService,
): Observable<HttpEvent<unknown>> {
  if (!isRefreshing) {
    isRefreshing = true;
    refreshTokenSubject.next(null);

    return triggerRefresh(http, authService).pipe(
      switchMap((refreshResult: unknown) => {
        isRefreshing = false;

        const newAccessToken = extractAccessToken(refreshResult, authService);

        if (!newAccessToken) {
          refreshTokenSubject.next(null);
          return throwError(() => new Error("Unable to refresh access token."));
        }

        refreshTokenSubject.next(newAccessToken);
        return next(attachBearerToken(req, newAccessToken));
      }),
      catchError((refreshErr) => {
        isRefreshing = false;
        refreshTokenSubject.next(null);
        return throwError(() => refreshErr);
      }),
    );
  }

  return refreshTokenSubject.pipe(
    filter((token): token is string => token !== null),
    take(1),
    switchMap((token) => next(attachBearerToken(req, token))),
  );
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const http = inject(HttpClient);
  const authService = inject(AuthService);
  const token = authService.getAccessToken();
  const isApiRequest = req.url.startsWith(environment.apiUrl);

  const isLogoutEndpoint = req.url.includes("/auth/logout");
  const isAuthEndpoint =
    req.url.includes("/auth/login") ||
    req.url.includes("/auth/register") ||
    req.url.includes("/auth/refresh") ||
    req.url.includes("/refresh-token");

  const requestToSend =
    token && isApiRequest && !isAuthEndpoint
      ? attachBearerToken(req, token)
      : req;

  return next(requestToSend).pipe(
    catchError((error: unknown) => {
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        isApiRequest &&
        !isLogoutEndpoint &&
        !isAuthEndpoint
      ) {
        return handle401Error(req, next, http, authService);
      }

      return throwError(() => error);
    }),
  );
};