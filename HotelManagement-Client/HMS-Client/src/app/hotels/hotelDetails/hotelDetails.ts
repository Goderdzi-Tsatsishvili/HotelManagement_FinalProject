import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HotelService } from '../services/hotel.service';
import { HotelDto, HotelImageDto } from '../models/hotel.models';

@Component({
  selector: 'app-hotel-details',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './hotelDetails.html',
  styleUrls: ['./hotelDetails.scss'],
})
export class HotelDetails implements OnInit {
  private route = inject(ActivatedRoute);
  private hotelService = inject(HotelService);

  readonly placeholderSlots = [0, 1, 2, 3];

  hotel = signal<HotelDto | null>(null);
  loading = signal<boolean>(false);
  notFound = signal<boolean>(false);

  sideImages = computed(() => {
    return this.hotel()?.hotelImages?.slice(1, 5) ?? [];
  });

  ngOnInit(): void {
    const idParam =
      this.route.snapshot.paramMap.get('hotelId') ?? this.route.snapshot.paramMap.get('id');
    const hotelId = Number(idParam);

    if (!idParam || Number.isNaN(hotelId) || hotelId <= 0) {
      this.notFound.set(true);
      return;
    }

    this.loadHotel(hotelId);
  }

  getFilledStars(rating?: number): string {
    const safeRating = Math.max(0, Math.min(5, Math.floor(rating ?? 0)));
    return '★'.repeat(safeRating);
  }

  getEmptyStars(rating?: number): string {
    const safeRating = Math.max(0, Math.min(5, Math.floor(rating ?? 0)));
    return '☆'.repeat(5 - safeRating);
  }

  getMainHotelImage(hotel: HotelDto): HotelImageDto | undefined {
    return hotel.hotelImages?.find((img) =>
      Boolean(img.isMain ?? (img as unknown as { IsMain?: boolean }).IsMain),
    );
  }

  private loadHotel(hotelId: number): void {
    this.loading.set(true);
    this.notFound.set(false);

    this.hotelService.getHotel(hotelId).subscribe({
      next: (res) => {
        const data = res?.result ?? null;
        if (!data) {
          this.hotel.set(null);
          this.notFound.set(true);
        } else {
          this.hotel.set(data);
        }
        this.loading.set(false);
      },
      error: () => {
        this.hotel.set(null);
        this.notFound.set(true);
        this.loading.set(false);
      },
    });
  }
}
