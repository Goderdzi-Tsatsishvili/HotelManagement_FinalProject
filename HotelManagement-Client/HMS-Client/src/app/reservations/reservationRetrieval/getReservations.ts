import { Component, OnInit, computed, inject, signal, DestroyRef } from '@angular/core';
import { DatePipe, CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Observable, of, switchMap, map, catchError } from 'rxjs';
import { ReservationService } from '../services/reservation.service';
import { HotelService } from '../../hotels/services/hotel.service';
import { RoomService } from '../../rooms/services/room.service';
import { ReviewService } from '../../reviews/services/review.services';
import { createReview } from '../../reviews/models/review.models';
import {
  CommonResponse,
  PagedResult,
  PagedRequestDto,
  ReservationForGettingDto,
  ReservationQueryParams,
} from '../models/reservation.models';

export type ReservationStatus = 'Upcoming' | 'Active' | 'Completed';
export type StatusFilter = 'all' | ReservationStatus;

export interface ActiveReviewTarget {
  id: number;
  roomId: number;
  roomName?: string;
}

@Component({
  selector: 'app-reservations',
  standalone: true,
  imports: [CommonModule, DatePipe, RouterLink, ReactiveFormsModule],
  templateUrl: './getReservations.html',
  styleUrls: ['./getReservations.scss'],
})
export class Reservations implements OnInit {
  private readonly reservationService = inject(ReservationService);
  private readonly hotelService = inject(HotelService);
  private readonly roomService = inject(RoomService);
  private readonly reviewService = inject(ReviewService);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  readonly reservations = signal<ReservationForGettingDto[]>([]);
  readonly loading = signal<boolean>(false);
  readonly cancellingId = signal<number | null>(null);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  readonly hotelNameFilter = signal<string>('');
  readonly roomNameFilter = signal<string>('');

  readonly query = signal<ReservationQueryParams>({
    hotelId: undefined,
    roomId: undefined,
    date: undefined,
    status: undefined,
  });

  readonly pagedRequest = signal<PagedRequestDto>({
    pageNumber: 1,
    pageSize: 10,
    sortBy: 'id',
    ascending: false,
  });

  readonly totalCount = signal<number | undefined>(undefined);
  readonly totalPagesFromApi = signal<number | undefined>(undefined);

  // Edit check-in / check-out dates modal state
  readonly activeEditReservation = signal<ReservationForGettingDto | null>(null);
  readonly editSubmitting = signal<boolean>(false);
  readonly editError = signal<string | null>(null);

  readonly editDatesForm = this.fb.nonNullable.group({
    checkInDate: this.fb.nonNullable.control<string>('', [Validators.required]),
    checkOutDate: this.fb.nonNullable.control<string>('', [Validators.required]),
  });

  // Review modal state
  readonly activeReviewReservation = signal<ActiveReviewTarget | null>(null);
  readonly reviewSubmitting = signal<boolean>(false);
  readonly reviewError = signal<string | null>(null);

  private static halfStepValidator(control: AbstractControl): ValidationErrors | null {
    const num = Number(control.value);
    if (Number.isNaN(num)) {
      return { invalidNumber: true };
    }
    return (num * 2) % 1 === 0 ? null : { halfStep: true };
  }

  readonly reviewForm = this.fb.nonNullable.group({
    rating: this.fb.nonNullable.control<number>(5, [
      Validators.required,
      Validators.min(0.5),
      Validators.max(5),
      Reservations.halfStepValidator,
    ]),
    comment: this.fb.nonNullable.control<string>('', [Validators.required]),
  });

  readonly hasActiveFilters = computed<boolean>(() => {
    const q = this.query();
    return Boolean(
      (q.hotelId != null && q.hotelId > 0) ||
      (q.roomId != null && q.roomId > 0) ||
      (q.date && q.date.trim() !== '') ||
      (q.status && q.status.trim() !== '') ||
      this.hotelNameFilter().trim() !== '' ||
      this.roomNameFilter().trim() !== '',
    );
  });

  readonly statusFilterValue = computed<StatusFilter>(() => {
    const raw = this.query().status?.trim().toLowerCase();
    if (raw === 'upcoming') return 'Upcoming';
    if (raw === 'active') return 'Active';
    if (raw === 'completed' || raw === 'past') return 'Completed';
    return 'all';
  });

  readonly currentPage = computed<number>(() => this.pagedRequest().pageNumber ?? 1);

  readonly totalPages = computed<number>(() => {
    const apiTotalPages = this.totalPagesFromApi();
    if (apiTotalPages && apiTotalPages > 0) {
      return apiTotalPages;
    }
    const total = this.totalCount();
    const size = this.pagedRequest().pageSize ?? 10;
    if (total !== undefined && size > 0) {
      return Math.max(1, Math.ceil(total / size));
    }
    return 0;
  });

  ngOnInit(): void {
    this.loadReservations();
  }

  toggleEditReservationModal(reservation: ReservationForGettingDto): void {
    if (this.editSubmitting()) return;

    const current = this.activeEditReservation();
    if (current?.id === reservation.id) {
      this.closeEditReservationModal();
      return;
    }

    this.editError.set(null);
    this.editDatesForm.reset({
      checkInDate: this.toDateInputValue(reservation.checkInDate),
      checkOutDate: this.toDateInputValue(reservation.checkOutDate),
    });
    this.activeEditReservation.set(reservation);
  }

  closeEditReservationModal(): void {
    if (this.editSubmitting()) return;
    this.activeEditReservation.set(null);
    this.editError.set(null);
  }

  submitEditReservation(): void {
    const target = this.activeEditReservation();
    if (!target) return;

    if (this.editDatesForm.invalid) {
      this.editDatesForm.markAllAsTouched();
      return;
    }

    const { checkInDate, checkOutDate } = this.editDatesForm.getRawValue();
    if (this.getNightsCount(checkInDate, checkOutDate) <= 0) {
      this.editError.set('Check-out date must be after check-in date.');
      return;
    }

    this.editSubmitting.set(true);
    this.editError.set(null);
    this.successMessage.set(null);

    const payload = { checkInDate, checkOutDate };
    const serviceAny = this.reservationService as unknown as {
      updateReservationDates?: (
        id: number,
        body: { checkInDate: string; checkOutDate: string },
      ) => ReturnType<ReservationService['cancelReservation']>;
      updateReservation?: (
        id: number,
        body: { checkInDate: string; checkOutDate: string },
      ) => ReturnType<ReservationService['cancelReservation']>;
      patchReservation?: (
        id: number,
        body: { checkInDate: string; checkOutDate: string },
      ) => ReturnType<ReservationService['cancelReservation']>;
    };

    const updateCall$ =
      serviceAny.updateReservationDates?.(target.id, payload) ??
      serviceAny.updateReservation?.(target.id, payload) ??
      serviceAny.patchReservation?.(target.id, payload);

    if (!updateCall$) {
      this.editSubmitting.set(false);
      this.editError.set('Reservation date update method is not configured on ReservationService yet.');
      return;
    }

    updateCall$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.editSubmitting.set(false);
        this.activeEditReservation.set(null);
        this.successMessage.set(`Reservation #${target.id} dates updated.`);
        this.loadReservations();
      },
      error: (err) => {
        this.editSubmitting.set(false);
        this.editError.set(
          err?.error?.message ?? 'Failed to update reservation dates. Please try again.',
        );
      },
    });
  }

  openReviewModal(
    reservation: ReservationForGettingDto & {
      roomId?: number | null;
      RoomId?: number | null;
      roomName?: string;
    },
  ): void {
    const roomId = Number(reservation.roomId ?? reservation.RoomId);
    if (!roomId || Number.isNaN(roomId) || roomId <= 0) {
      this.errorMessage.set('Unable to determine the room for this reservation.');
      return;
    }

    this.reviewError.set(null);
    this.reviewForm.reset({
      rating: 5,
      comment: '',
    });
    this.activeReviewReservation.set({
      id: reservation.id,
      roomId,
      roomName: reservation.roomName,
    });
  }

  closeReviewModal(): void {
    if (this.reviewSubmitting()) return;
    this.activeReviewReservation.set(null);
    this.reviewError.set(null);
  }

  submitReview(): void {
    const target = this.activeReviewReservation();
    if (!target) return;

    if (this.reviewForm.invalid) {
      this.reviewForm.markAllAsTouched();
      return;
    }

    if (!target.roomId || target.roomId <= 0) {
      this.reviewError.set('Missing room ID for this reservation.');
      return;
    }

    this.reviewSubmitting.set(true);
    this.reviewError.set(null);

    const { rating, comment } = this.reviewForm.getRawValue();
    const numericRating = Number(rating);

    const payload: createReview = {
      rating: Number.isNaN(numericRating) ? 5 : numericRating,
      comment: comment.trim(),
    };

    this.reviewService
      .createReview(target.roomId, payload)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.reviewSubmitting.set(false);
          this.activeReviewReservation.set(null);
          this.successMessage.set(`Review submitted for Reservation #${target.id}.`);
        },
        error: (err) => {
          this.reviewSubmitting.set(false);
          this.reviewError.set(
            err?.error?.message || 'Failed to submit review. Please try again.',
          );
        },
      });
  }

  onHotelNameFilterChange(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.hotelNameFilter.set(value);
    this.query.update((prev) => ({
      ...prev,
      hotelId: undefined,
      roomId: undefined,
    }));
    this.resetToFirstPageAndReload();
  }

  onRoomNameFilterChange(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.roomNameFilter.set(value);
    this.query.update((prev) => ({
      ...prev,
      roomId: undefined,
    }));
    this.resetToFirstPageAndReload();
  }

  onDateFilterChange(event: Event): void {
    const value = (event.target as HTMLInputElement).value.trim();
    this.query.update((prev) => ({
      ...prev,
      date: value || undefined,
    }));
    this.resetToFirstPageAndReload();
  }

  onStatusFilterChange(event: Event): void {
    const selected = (event.target as HTMLSelectElement).value as StatusFilter;
    const status: ReservationStatus | undefined = selected === 'all' ? undefined : selected;
    this.query.update((prev) => ({ ...prev, status }));
    this.resetToFirstPageAndReload();
  }

  onSortByChange(event: Event): void {
    const sortBy = (event.target as HTMLSelectElement).value;
    this.pagedRequest.update((prev) => ({ ...prev, sortBy }));
    this.resetToFirstPageAndReload();
  }

  onSortOrderChange(event: Event): void {
    const ascending = (event.target as HTMLSelectElement).value === 'asc';
    this.pagedRequest.update((prev) => ({ ...prev, ascending }));
    this.resetToFirstPageAndReload();
  }

  onPageSizeChange(event: Event): void {
    const pageSize = Number((event.target as HTMLSelectElement).value) || 10;
    this.pagedRequest.update((prev) => ({
      ...prev,
      pageSize,
      pageNumber: 1,
    }));
    this.loadReservations();
  }

  onPageChange(nextPage: number): void {
    if (nextPage < 1 || this.loading()) return;
    const maxPage = this.totalPages();
    if (maxPage > 0 && nextPage > maxPage) return;

    this.pagedRequest.update((prev) => ({
      ...prev,
      pageNumber: nextPage,
    }));
    this.loadReservations();
  }

  onResetFilters(): void {
    this.hotelNameFilter.set('');
    this.roomNameFilter.set('');
    this.query.set({
      hotelId: undefined,
      roomId: undefined,
      date: undefined,
      status: undefined,
    });
    this.pagedRequest.set({
      pageNumber: 1,
      pageSize: 10,
      sortBy: 'id',
      ascending: false,
    });
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.loadReservations();
  }

  onCancelReservation(reservationId: number): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.cancellingId.set(reservationId);

    this.reservationService
      .cancelReservation(reservationId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.cancellingId.set(null);
          this.successMessage.set(`Reservation #${reservationId} cancelled.`);
          this.loadReservations();
        },
        error: (err) => {
          this.cancellingId.set(null);
          this.errorMessage.set(
            err?.error?.message ?? 'Could not cancel reservation. Please try again.',
          );
        },
      });
  }

  getNightsCount(checkIn: string, checkOut: string): number {
    const startMs = Date.parse(checkIn);
    const endMs = Date.parse(checkOut);
    if (Number.isNaN(startMs) || Number.isNaN(endMs) || endMs <= startMs) {
      return 0;
    }
    return Math.round((endMs - startMs) / (1000 * 60 * 60 * 24));
  }

  private toDateInputValue(dateStr: string | undefined): string {
    if (!dateStr) return '';
    if (/^\d{4}-\d{2}-\d{2}$/.test(dateStr)) return dateStr;
    const parsed = new Date(dateStr);
    if (Number.isNaN(parsed.getTime())) return '';
    return parsed.toISOString().slice(0, 10);
  }

  private resetToFirstPageAndReload(): void {
    this.pagedRequest.update((prev) => ({ ...prev, pageNumber: 1 }));
    this.loadReservations();
  }

  private extractItemsList(res: unknown): Array<Record<string, unknown>> {
    const obj = res as Record<string, unknown> | null;
    const container = (obj?.['result'] ?? obj?.['data'] ?? res) as
      | Record<string, unknown>
      | Array<Record<string, unknown>>
      | null;

    if (Array.isArray(container)) {
      return container;
    }

    const items = container?.['items'] ?? container?.['data'] ?? [];
    return Array.isArray(items) ? (items as Array<Record<string, unknown>>) : [];
  }

  private resolveHotelId(): Observable<number | undefined> {
    const currentId = this.query().hotelId;
    if (currentId != null && currentId > 0) {
      return of(currentId);
    }

    const name = this.hotelNameFilter().trim();
    if (!name) {
      return of(undefined);
    }

    return this.hotelService.searchHotels({ name } as never).pipe(
      map((res: unknown) => {
        const list = this.extractItemsList(res);
        const match = list.find(
          (h) =>
            String(h['name'] ?? h['Name'] ?? '')
              .trim()
              .toLowerCase() === name.toLowerCase(),
        );
        const id = Number(match?.['id'] ?? match?.['Id']);
        return !Number.isNaN(id) && id > 0 ? id : undefined;
      }),
      catchError(() => of(undefined)),
    );
  }

  private resolveRoomId(hotelId: number | undefined): Observable<number | undefined> {
    const currentId = this.query().roomId;
    if (currentId != null && currentId > 0) {
      return of(currentId);
    }

    const roomName = this.roomNameFilter().trim().toLowerCase();
    if (!roomName || !hotelId || hotelId <= 0) {
      return of(undefined);
    }

    return this.roomService.getRoomsByHotel(hotelId, { pageNumber: 1, pageSize: 100 }).pipe(
      map((res: unknown) => {
        const list = this.extractItemsList(res);
        const exactMatch = list.find(
          (r) =>
            String(r['name'] ?? r['Name'] ?? '')
              .trim()
              .toLowerCase() === roomName,
        );
        const partialMatch =
          exactMatch ??
          list.find((r) =>
            String(r['name'] ?? r['Name'] ?? '')
              .trim()
              .toLowerCase()
              .includes(roomName),
          );
        const id = Number(partialMatch?.['id'] ?? partialMatch?.['Id']);
        return !Number.isNaN(id) && id > 0 ? id : undefined;
      }),
      catchError(() => of(undefined)),
    );
  }

  private buildCleanQuery(base: ReservationQueryParams): ReservationQueryParams {
    const clean: ReservationQueryParams = {};

    if (base.hotelId != null && base.hotelId > 0) {
      clean.hotelId = base.hotelId;
    }
    if (base.roomId != null && base.roomId > 0) {
      clean.roomId = base.roomId;
    }
    if (base.date && base.date.trim() !== '') {
      clean.date = base.date.trim();
    }
    if (base.status && base.status.trim() !== '') {
      clean.status = base.status.trim();
    }

    return clean;
  }

  private loadReservations(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    const request$ = !this.hasActiveFilters()
      ? this.reservationService.getReservationsOfGuest(this.pagedRequest())
      : this.resolveHotelId().pipe(
          switchMap((resolvedHotelId) => {
            if (this.hotelNameFilter().trim() && !resolvedHotelId) {
              return of(null);
            }

            return this.resolveRoomId(resolvedHotelId).pipe(
              switchMap((resolvedRoomId) => {
                if (this.roomNameFilter().trim() && !resolvedRoomId) {
                  return of(null);
                }

                const effectiveQuery = this.buildCleanQuery({
                  ...this.query(),
                  hotelId: resolvedHotelId ?? this.query().hotelId,
                  roomId: resolvedRoomId ?? this.query().roomId,
                });

                this.query.set(effectiveQuery);
                return this.reservationService.getReservationsBySearch(
                  this.pagedRequest(),
                  effectiveQuery,
                );
              }),
            );
          }),
        );

    request$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (response) => {
        if (response === null) {
          this.reservations.set([]);
          this.totalCount.set(0);
          this.totalPagesFromApi.set(0);
          this.loading.set(false);
          return;
        }
        this.handleReservationsResponse(response);
      },
      error: (err) => this.handleReservationsError(err),
    });
  }

  private handleReservationsResponse(
    response:
      | CommonResponse<PagedResult<ReservationForGettingDto>>
      | PagedResult<ReservationForGettingDto>,
  ): void {
    const payload =
      response && 'result' in response && response.result
        ? response.result
        : (response as PagedResult<ReservationForGettingDto> | null);

    const items =
      payload?.items ?? (payload as unknown as { data?: ReservationForGettingDto[] })?.data ?? [];

    this.reservations.set(Array.isArray(items) ? (items as ReservationForGettingDto[]) : []);

    const rawPayload = payload as unknown as Record<string, unknown> | null;
    this.totalCount.set(
      (rawPayload?.['totalCount'] as number | undefined) ??
        (rawPayload?.['TotalCount'] as number | undefined),
    );
    this.totalPagesFromApi.set(
      (rawPayload?.['totalPages'] as number | undefined) ??
        (rawPayload?.['TotalPages'] as number | undefined),
    );
    this.loading.set(false);
  }

  private handleReservationsError(err: unknown): void {
    const apiErr = err as { error?: { message?: string } };
    this.loading.set(false);
    this.reservations.set([]);
    this.errorMessage.set(apiErr?.error?.message ?? 'Failed to load reservations.');
  }
}