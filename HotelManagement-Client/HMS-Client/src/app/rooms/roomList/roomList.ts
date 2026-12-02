import { CommonModule } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../auth/services/auth.service';
import { HotelService } from '../../hotels/services/hotel.service';
import { HotelDto } from '../../hotels/models/hotel.models';
import { RoomService } from '../services/room.service';
import { RoomDto, RoomPagedRequest, RoomPagedResult, CommonResponse } from '../models/room.models';

@Component({
  selector: 'app-room-list',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './roomList.html',
  styleUrl: './roomList.scss',
})
export class RoomList implements OnInit {
  readonly authService = inject(AuthService);
  readonly hotelService = inject(HotelService);

  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly roomService = inject(RoomService);
  private readonly destroyRef = inject(DestroyRef);

  readonly hotelId = signal<number | null>(null);
  readonly hotel = signal<HotelDto | null>(null);
  readonly rooms = signal<RoomDto[]>([]);
  readonly loading = signal<boolean>(false);
  readonly error = signal<string | null>(null);

  readonly showFilters = signal<boolean>(false);
  readonly maxPriceFilter = signal<number | null>(null);
  readonly dateFilter = signal<string>('');

  readonly pageNumber = signal<number>(1);
  readonly pageSize = signal<number>(10);
  readonly totalPages = signal<number>(1);

  ngOnInit(): void {
    const idParam = this.route.snapshot.paramMap.get('hotelId');
    const parsedId = Number(idParam);
    
    if (!idParam || Number.isNaN(parsedId) || parsedId <= 0) {
      this.error.set('Invalid hotel ID.');
      return;
    }
    
    this.hotelId.set(parsedId);
    this.loadHotel(parsedId);
    this.loadRooms();
  }

  loadRooms(): void {
    const hId = this.hotelId();
    if (hId === null) return;

    this.loading.set(true);
    this.error.set(null);

    const query: RoomPagedRequest = {
      pageNumber: this.pageNumber(),
      pageSize: this.pageSize(),
      maxPrice: this.maxPriceFilter() ?? undefined,
      date: this.dateFilter() || undefined,
    };

    const hasActiveFilters = this.maxPriceFilter() !== null || Boolean(this.dateFilter().trim());

    const request$ = hasActiveFilters
      ? this.roomService.searchRooms(
          hId,
          {
            maxPrice: this.maxPriceFilter() ?? undefined,
            date: this.dateFilter() || undefined,
          },
          query,
        )
      : this.roomService.getRoomsByHotel(hId, query);

    request$
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: (res) => {
          const { items, totalPages } = this.extractRoomsPayload(res);
          this.rooms.set(items);
          this.totalPages.set(Math.max(1, totalPages));
        },
        error: () => {
          this.rooms.set([]);
          this.totalPages.set(1);
          this.error.set('Failed to load rooms for this hotel.');
        },
      });
  }

  private loadHotel(hotelId: number): void {
    this.hotelService
      .getHotel(hotelId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          const fetchedHotel =
            res && typeof res === 'object' && 'result' in res
              ? (res.result as HotelDto | null | undefined)
              : (res as HotelDto | null | undefined);
          this.hotel.set(fetchedHotel ?? null);
        },
        error: () => {
          this.hotel.set(null);
        },
      });
  }

  toggleFilters(): void {
    this.showFilters.update((open) => !open);
  }

  closeFilters(): void {
    this.showFilters.set(false);
  }

  onMaxPriceChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    const val = Number(input.value);
    this.maxPriceFilter.set(Number.isNaN(val) ? null : val);
  }

  onDateChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.dateFilter.set(input.value);
  }

  applyFilters(): void {
    this.pageNumber.set(1);
    this.showFilters.set(false);
    this.loadRooms();
  }

  clearFilters(): void {
    this.maxPriceFilter.set(null);
    this.dateFilter.set('');
    this.pageNumber.set(1);
    this.showFilters.set(false);
    this.loadRooms();
  }

  previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((p) => p - 1);
      this.loadRooms();
    }
  }

  nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((p) => p + 1);
      this.loadRooms();
    }
  }

  goToRoomDetails(roomId: number | string): void {
    const hId = this.hotelId();
    if (hId === null) return;
    void this.router.navigate(['/hotels', hId, 'rooms', roomId]);
  }

  goToEditRoom(roomId: number | string, event?: Event): void {
    event?.stopPropagation();
    const hId = this.hotelId();
    if (hId === null) return;
    void this.router.navigate(['/admin', 'hotels', hId, 'rooms', roomId, 'edit']);
  }

  private extractRoomsPayload(res: CommonResponse<RoomPagedResult<RoomDto>> | RoomDto[]): {
    items: RoomDto[];
    totalPages: number;
  } {
    if (Array.isArray(res)) {
      return { items: res, totalPages: 1 };
    }

    const paged = res?.result;
    if (Array.isArray(paged)) {
      return { items: paged, totalPages: 1 };
    }

    if (paged && typeof paged === 'object') {
      const items = Array.isArray(paged.items) ? paged.items : [];
      const pages =
        typeof paged.totalPages === 'number' && paged.totalPages > 0 ? paged.totalPages : 1;
      return { items, totalPages: pages };
    }

    return { items: [], totalPages: 1 };
  }
}
