import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ReservationService } from '../services/reservation.service';
import { ReservationForCreatingDto } from '../models/reservation.models';
import { RoomService } from '../../rooms/services/room.service';
import { RoomDto, RoomImageDto } from '../../rooms/models/room.models';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-create-reservation',
  standalone: true,
  imports: [RouterLink, DecimalPipe, FormsModule],
  templateUrl: './createReservation.html',
  styleUrls: ['./createReservation.scss'],
})
export class CreateReservation implements OnInit {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private reservationService = inject(ReservationService);
  private roomService = inject(RoomService);

  hotelId = signal<number | null>(null);
  roomId = signal<number | null>(null);
  room = signal<RoomDto | null>(null);
  loadingRoom = signal<boolean>(false);

  checkInDate = signal<string>('');
  checkOutDate = signal<string>('');

  submitting = signal<boolean>(false);
  errorMessage = signal<string | null>(null);
  successMessage = signal<string | null>(null);

  backLink = computed<(number | string)[]>(() => {
    const rId = this.roomId();
    const hId = this.hotelId();
    if (hId && rId) {
      return ['/hotels', hId, 'rooms', rId];
    }
    if (rId) {
      return ['/rooms', rId];
    }
    return ['/rooms'];
  });

  mainImageUrl = computed<string | null>(() => {
    const currentRoom = this.room();
    const images: RoomImageDto[] = currentRoom?.roomImages ?? [];
    if (!images.length) {
      return null;
    }
    return (
      images.find((img) => Boolean(img.isMain ?? (img as unknown as { IsMain?: boolean }).IsMain))
        ?.url ??
      images[0]?.url ??
      null
    );
  });

  nightsCount = computed<number>(() => {
    const start = this.checkInDate();
    const end = this.checkOutDate();
    if (!start || !end) {
      return 0;
    }
    const startMs = Date.parse(start);
    const endMs = Date.parse(end);
    if (Number.isNaN(startMs) || Number.isNaN(endMs) || endMs <= startMs) {
      return 0;
    }
    return Math.round((endMs - startMs) / (1000 * 60 * 60 * 24));
  });

  estimatedTotal = computed<number>(() => {
    const nightlyRate = this.room()?.price ?? 0;
    const nights = this.nightsCount();
    return nightlyRate * nights;
  });

  ngOnInit(): void {
    this.route.paramMap.subscribe((params) => {
      const parentParams = this.route.parent?.snapshot.paramMap;
      const queryParams = this.route.snapshot.queryParamMap;

      const rawHotelId =
        params.get('hotelId') ?? parentParams?.get('hotelId') ?? queryParams.get('hotelId');
      const rawRoomId =
        params.get('roomId') ?? params.get('id') ?? parentParams?.get('roomId') ?? null;

      const parsedHotelId = rawHotelId ? Number(rawHotelId) : null;
      const parsedRoomId = rawRoomId ? Number(rawRoomId) : null;

      this.hotelId.set(
        parsedHotelId && !Number.isNaN(parsedHotelId) && parsedHotelId > 0 ? parsedHotelId : null,
      );
      this.roomId.set(
        parsedRoomId && !Number.isNaN(parsedRoomId) && parsedRoomId > 0 ? parsedRoomId : null,
      );

      if (this.roomId()) {
        this.loadRoom(this.roomId()!, this.hotelId());
      }
    });
  }

  onRoomIdChange(event: Event): void {
    const value = Number((event.target as HTMLInputElement).value.trim());
    this.roomId.set(value > 0 && !Number.isNaN(value) ? value : null);
  }

  onCheckInChange(event: Event): void {
    const nextCheckIn = (event.target as HTMLInputElement).value;
    this.checkInDate.set(nextCheckIn);
    if (this.checkOutDate() && nextCheckIn && this.checkOutDate() <= nextCheckIn) {
      this.checkOutDate.set('');
    }
  }

  onCheckOutChange(event: Event): void {
    this.checkOutDate.set((event.target as HTMLInputElement).value);
  }

  onCancel(): void {
    this.router.navigate(this.backLink());
  }

  onSubmit(event: Event): void {
    event.preventDefault();
    this.errorMessage.set(null);
    this.successMessage.set(null);

    const rId = this.roomId();
    const hId =
      (this.hotelId() ??
        Number(
          (this.room() as Record<string, unknown> | null)?.['hotelId'] ??
            (this.room() as Record<string, unknown> | null)?.['HotelId'] ??
            0,
        )) ||
      null;
    const start = this.checkInDate().trim();
    const end = this.checkOutDate().trim();

    if (!rId || rId <= 0) {
      this.errorMessage.set('Please provide a valid room.');
      return;
    }

    if (!hId || hId <= 0) {
      this.errorMessage.set('Missing hotel context for this room.');
      return;
    }

    if (!start || !end) {
      this.errorMessage.set('Please select both check-in and check-out dates.');
      return;
    }

    if (Date.parse(end) <= Date.parse(start)) {
      this.errorMessage.set('Check-out date must be after check-in date.');
      return;
    }

    const dto: ReservationForCreatingDto = {
      roomId: rId,
      checkInDate: start,
      checkOutDate: end,
    };

    this.submitting.set(true);

    this.reservationService.createReservation(hId, dto).subscribe({
      next: () => {
        this.submitting.set(false);
        this.successMessage.set('Reservation created successfully.');
        this.router.navigate(this.backLink());
      },
      error: (err) => {
        this.submitting.set(false);
        this.errorMessage.set(
          err?.error?.message ?? 'Could not create reservation. Please check dates and try again.',
        );
      },
    });
  }

  private loadRoom(roomId: number, hotelId: number | null): void {
    this.loadingRoom.set(true);

    const request$ =
      hotelId && this.roomService.getRoomById.length >= 2
        ? (
            this.roomService.getRoomById as (
              h: number,
              r: number,
            ) => ReturnType<RoomService['getRoomById']>
          )(hotelId, roomId)
        : (this.roomService.getRoomById as (r: number) => ReturnType<RoomService['getRoomById']>)(
            roomId,
          );

    request$.subscribe({
      next: (response: unknown) => {
        const res = response as Record<string, unknown>;
        const resolved = (res?.['result'] ?? res?.['data'] ?? response) as RoomDto | null;
        this.room.set(resolved ?? null);
        this.loadingRoom.set(false);
      },
      error: () => {
        this.loadingRoom.set(false);
      },
    });
  }
}
