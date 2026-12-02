import { Component, OnInit, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../auth/services/auth.service';
import { HotelService } from '../services/hotel.service';
import { HotelDto, PagedResult, HotelImageDto } from '../models/hotel.models';

@Component({
  selector: 'app-hotel-list',
  standalone: true,
  imports: [],
  templateUrl: './hotelList.html',
  styleUrls: ['./hotelList.scss'],
})
export class HotelList implements OnInit {
  readonly authService = inject(AuthService);
  private hotelService = inject(HotelService);
  private router = inject(Router);

  readonly stars = [1, 2, 3, 4, 5];

  showFilters = signal<boolean>(false);
  countryFilter = signal<string>('');
  cityFilter = signal<string>('');
  ratingFilter = signal<number>(0);

  hotels = signal<HotelDto[]>([]);
  pageNumber = signal<number>(1);
  pageSize = signal<number>(9);
  totalPages = signal<number>(1);
  loading = signal<boolean>(false);

  constructor() {
    effect(() => {
      const page = this.pageNumber();
      const size = this.pageSize();
      const country = this.countryFilter().trim();
      const city = this.cityFilter().trim();
      const rating = this.ratingFilter();

      this.fetchHotels({
        pageNumber: page,
        pageSize: size,
        country: country || undefined,
        city: city || undefined,
        rating: rating > 0 ? rating : undefined,
      });
    });
  }

  ngOnInit(): void {}

  toggleFilters(): void {
    this.showFilters.update((prev) => !prev);
  }

  closeFilters(): void {
    this.showFilters.set(false);
  }

  onCountryFilterChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.countryFilter.set(input.value);
    this.pageNumber.set(1);
  }

  onCityFilterChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.cityFilter.set(input.value);
    this.pageNumber.set(1);
  }

  setRating(star: number): void {
    this.ratingFilter.update((current) => (current === star ? 0 : star));
    this.pageNumber.set(1);
  }

  getStarFillPercent(star: number): number {
    const rating = this.ratingFilter();
    if (rating >= star) {
      return 100;
    }
    if (rating >= star - 0.5) {
      return 50;
    }
    return 0;
  }

  getMainHotelImage(hotel: HotelDto): HotelImageDto | undefined {
    return hotel.hotelImages?.find((img) =>
      Boolean(img.isMain ?? (img as unknown as { IsMain?: boolean }).IsMain),
    );
  }

  applyFilters(): void {
    this.pageNumber.set(1);
    this.showFilters.set(false);
  }

  clearFilters(): void {
    this.countryFilter.set('');
    this.cityFilter.set('');
    this.ratingFilter.set(0);
    this.pageNumber.set(1);
  }

  previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((prev) => prev - 1);
    }
  }

  nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((prev) => prev + 1);
    }
  }

  goToHotelDetails(hotelId: number): void {
    void this.router.navigate(['/hotels', hotelId]);
  }

  goToEditHotel(hotelId: number, event?: Event): void {
    event?.stopPropagation();
    void this.router.navigate(['/admin/hotels', hotelId, 'edit']);
  }

  private fetchHotels(query: {
    pageNumber: number;
    pageSize: number;
    country?: string;
    city?: string;
    rating?: number;
  }): void {
    const hasSearch = Boolean(query.country || query.city || query.rating);

    this.loading.set(true);

    const request$ = hasSearch
      ? this.hotelService.searchHotels(
          {
            country: query.country,
            city: query.city,
            rating: query.rating,
          },
          {
            pageNumber: query.pageNumber,
            pageSize: query.pageSize,
          },
        )
      : this.hotelService.getAllHotels({
          pageNumber: query.pageNumber,
          pageSize: query.pageSize,
        });

    request$.subscribe({
      next: (res) => {
        const payload = res?.result;
        const { items, totalPages } = this.extractPagedHotels(payload, query.pageSize);

        this.hotels.set(items);
        this.totalPages.set(totalPages);
        this.loading.set(false);
      },
      error: () => {
        this.hotels.set([]);
        this.totalPages.set(1);
        this.loading.set(false);
      },
    });
  }

  private extractPagedHotels(
    result: PagedResult<HotelDto> | HotelDto[] | undefined | null,
    pageSize: number,
  ): { items: HotelDto[]; totalPages: number } {
    if (!result) {
      return { items: [], totalPages: 1 };
    }

    if (Array.isArray(result)) {
      return { items: result, totalPages: 1 };
    }

    const items = result.items ?? result.data ?? [];
    const computedTotalPages =
      result.totalPages ??
      (typeof result.totalCount === 'number'
        ? Math.max(1, Math.ceil(result.totalCount / pageSize))
        : 1);

    return {
      items,
      totalPages: Math.max(1, computedTotalPages),
    };
  }
}