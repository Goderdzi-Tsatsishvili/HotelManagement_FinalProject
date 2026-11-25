import { Component, OnInit, computed, inject, signal, DestroyRef } from '@angular/core';
import { CommonModule, DatePipe, DecimalPipe, DOCUMENT } from '@angular/common';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { ReviewService } from '../services/review.services';
import { getReview } from '../models/review.models';

export type ReviewSortOption = 'newest' | 'oldest' | 'highest' | 'lowest';

export interface ActiveEditReviewTarget {
  id: number;
  roomId: number;
}

@Component({
  selector: 'app-get-reviews',
  standalone: true,
  imports: [CommonModule, DatePipe, DecimalPipe, RouterLink, ReactiveFormsModule],
  templateUrl: './getReviews.html',
  styleUrls: ['./getReviews.scss'],
})
export class GetReviews implements OnInit {
  private readonly reviewService = inject(ReviewService);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private readonly document = inject(DOCUMENT);

  readonly allReviews = signal<getReview[]>([]);
  readonly loading = signal<boolean>(false);
  readonly deletingId = signal<number | null>(null);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  // Filter & Sort signals
  readonly roomIdFilter = signal<string>('');
  readonly minRatingFilter = signal<number>(0);
  readonly sortBy = signal<ReviewSortOption>('newest');

  // Pagination signals
  readonly currentPage = signal<number>(1);
  readonly pageSize = signal<number>(9);

  // Edit modal signals
  readonly activeEditReview = signal<ActiveEditReviewTarget | null>(null);
  readonly editSubmitting = signal<boolean>(false);
  readonly editError = signal<string | null>(null);

  private static halfStepValidator(control: AbstractControl): ValidationErrors | null {
    const num = Number(control.value);
    if (Number.isNaN(num)) {
      return { invalidNumber: true };
    }
    return (num * 2) % 1 === 0 ? null : { halfStep: true };
  }

  readonly editReviewForm = this.fb.nonNullable.group({
    rating: this.fb.nonNullable.control<number>(5, [
      Validators.required,
      Validators.min(0.5),
      Validators.max(5),
      GetReviews.halfStepValidator,
    ]),
    comment: this.fb.nonNullable.control<string>('', [Validators.required]),
  });

  readonly filteredAndSortedReviews = computed<getReview[]>(() => {
    const roomQuery = this.roomIdFilter().trim();
    const minRating = this.minRatingFilter();
    const sort = this.sortBy();

    const filtered = this.allReviews().filter((review) => {
      if (roomQuery && String(review.roomId) !== roomQuery) {
        return false;
      }
      if (minRating > 0 && review.rating < minRating) {
        return false;
      }
      return true;
    });

    return [...filtered].sort((a, b) => {
      switch (sort) {
        case 'oldest':
          return this.getTimestamp(a) - this.getTimestamp(b);
        case 'highest':
          return b.rating - a.rating || this.getTimestamp(b) - this.getTimestamp(a);
        case 'lowest':
          return a.rating - b.rating || this.getTimestamp(b) - this.getTimestamp(a);
        case 'newest':
        default:
          return this.getTimestamp(b) - this.getTimestamp(a);
      }
    });
  });

  readonly totalCount = computed<number>(() => this.filteredAndSortedReviews().length);

  readonly totalPages = computed<number>(() => {
    const total = this.totalCount();
    const size = this.pageSize();
    return total > 0 ? Math.max(1, Math.ceil(total / size)) : 0;
  });

  readonly reviews = computed<getReview[]>(() => {
    const page = this.currentPage();
    const size = this.pageSize();
    const startIndex = (page - 1) * size;
    return this.filteredAndSortedReviews().slice(startIndex, startIndex + size);
  });

  ngOnInit(): void {
    this.loadReviews();
  }

  onRoomIdFilterChange(event: Event): void {
    this.roomIdFilter.set((event.target as HTMLInputElement).value);
    this.currentPage.set(1);
  }

  onMinRatingFilterChange(event: Event): void {
    const raw = (event.target as HTMLSelectElement).value;
    const parsed = Number(raw);
    this.minRatingFilter.set(Number.isNaN(parsed) ? 0 : parsed);
    this.currentPage.set(1);
  }

  onSortByChange(event: Event): void {
    this.sortBy.set((event.target as HTMLSelectElement).value as ReviewSortOption);
    this.currentPage.set(1);
  }

  onResetFilters(): void {
    this.roomIdFilter.set('');
    this.minRatingFilter.set(0);
    this.sortBy.set('newest');
    this.currentPage.set(1);
    this.errorMessage.set(null);
    this.successMessage.set(null);
  }

  onPageChange(nextPage: number): void {
    if (nextPage < 1 || this.loading()) return;
    const maxPage = this.totalPages();
    if (maxPage > 0 && nextPage > maxPage) return;
    this.currentPage.set(nextPage);
  }

  openEditModal(review: getReview): void {
    this.editError.set(null);
    this.editReviewForm.reset({
      rating: review.rating,
      comment: review.comment,
    });
    this.activeEditReview.set({
      id: review.id,
      roomId: review.roomId,
    });
    this.document.body.style.overflow = 'hidden';
  }

  closeEditModal(): void {
    if (this.editSubmitting()) return;
    this.activeEditReview.set(null);
    this.editError.set(null);
    this.document.body.style.overflow = '';
  }

  submitEditReview(): void {
    const target = this.activeEditReview();
    if (!target) return;

    if (this.editReviewForm.invalid) {
      this.editReviewForm.markAllAsTouched();
      return;
    }

    this.editSubmitting.set(true);
    this.editError.set(null);
    this.successMessage.set(null);

    const { rating, comment } = this.editReviewForm.getRawValue();
    const numericRating = Number(rating);
    const trimmedComment = comment.trim();
    const patchPayload = { rating: numericRating, comment: trimmedComment };

    const serviceAny = this.reviewService as unknown as {
      patchReview?: (
        id: number,
        payload: { rating: number; comment: string },
      ) => ReturnType<ReviewService['createReview']>;
      updateReview?: (
        id: number,
        payload: { rating: number; comment: string },
      ) => ReturnType<ReviewService['createReview']>;
      editReview?: (
        id: number,
        payload: { rating: number; comment: string },
      ) => ReturnType<ReviewService['createReview']>;
    };

    const patchCall$ =
      serviceAny.patchReview?.(target.id, patchPayload) ??
      serviceAny.updateReview?.(target.id, patchPayload) ??
      serviceAny.editReview?.(target.id, patchPayload);

    if (!patchCall$) {
      this.editSubmitting.set(false);
      this.editError.set('Review PATCH method is not configured on ReviewService yet.');
      return;
    }

    patchCall$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.editSubmitting.set(false);
        this.activeEditReview.set(null);
        this.document.body.style.overflow = '';
        this.allReviews.update((list) =>
          list.map((item) =>
            item.id === target.id
              ? { ...item, rating: numericRating, comment: trimmedComment }
              : item,
          ),
        );
        this.successMessage.set(`Review #${target.id} updated.`);
      },
      error: (err) => {
        this.editSubmitting.set(false);
        this.editError.set(err?.error?.message || 'Failed to update review. Please try again.');
      },
    });
  }

  onDeleteReview(reviewId: number): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.deletingId.set(reviewId);

    const serviceAny = this.reviewService as unknown as {
      deleteReview?: (id: number) => ReturnType<ReviewService['createReview']>;
    };

    if (!serviceAny.deleteReview) {
      this.deletingId.set(null);
      this.errorMessage.set('Review delete endpoint is not configured on ReviewService yet.');
      return;
    }

    serviceAny
      .deleteReview(reviewId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.deletingId.set(null);
          this.allReviews.update((list) => list.filter((r) => r.id !== reviewId));
          const maxPage = this.totalPages();
          if (maxPage > 0 && this.currentPage() > maxPage) {
            this.currentPage.set(maxPage);
          }
          this.successMessage.set(`Review #${reviewId} deleted.`);
        },
        error: (err) => {
          this.deletingId.set(null);
          this.errorMessage.set(err?.error?.message || 'Could not delete review. Please try again.');
        },
      });
  }

  private loadReviews(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    const serviceAny = this.reviewService as unknown as {
      getMyReviews?: () => ReturnType<ReviewService['createReview']>;
      getReviewsOfGuest?: () => ReturnType<ReviewService['createReview']>;
      getUserReviews?: () => ReturnType<ReviewService['createReview']>;
      getReviews?: () => ReturnType<ReviewService['createReview']>;
    };

    const fetchCall$ =
      serviceAny.getMyReviews?.() ??
      serviceAny.getReviewsOfGuest?.() ??
      serviceAny.getUserReviews?.() ??
      serviceAny.getReviews?.();

    if (!fetchCall$) {
      this.loading.set(false);
      this.errorMessage.set('Review retrieval method is not configured on ReviewService yet.');
      return;
    }

    fetchCall$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (response: unknown) => {
        const rawItems = this.extractItemsList(response);
        const mapped: getReview[] = rawItems.map((item) => ({
          id: Number(item['id'] ?? item['Id'] ?? 0),
          guestId: String(item['guestId'] ?? item['GuestId'] ?? ''),
          roomId: Number(item['roomId'] ?? item['RoomId'] ?? 0),
          rating: Number(item['rating'] ?? item['Rating'] ?? 0),
          comment: String(item['comment'] ?? item['Comment'] ?? ''),
          createdAt: String(item['createdAt'] ?? item['CreatedAt'] ?? ''),
        }));

        this.allReviews.set(mapped);
        this.currentPage.set(1);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        const apiErr = err as { error?: { message?: string } };
        this.loading.set(false);
        this.allReviews.set([]);
        this.errorMessage.set(apiErr?.error?.message ?? 'Failed to load your reviews.');
      },
    });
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

  private getTimestamp(review: getReview): number {
    if (!review.createdAt) return review.id;
    const parsed = Date.parse(review.createdAt);
    return Number.isNaN(parsed) ? review.id : parsed;
  }
}