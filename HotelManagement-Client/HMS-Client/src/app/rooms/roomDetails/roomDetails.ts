import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { RoomService } from '../services/room.service';
import { CommonResponse, RoomDto, RoomImageDto } from '../models/room.models';

@Component({
  selector: 'app-room-details',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './roomDetails.html',
  styleUrls: ['./roomDetails.scss'],
})
export class RoomDetails implements OnInit {
  private route = inject(ActivatedRoute);
  private roomService = inject(RoomService);

  hotelId = signal<number | null>(null);
  roomId = signal<number | null>(null);
  room = signal<RoomDto | null>(null);
  loading = signal<boolean>(false);
  errorMessage = signal<string | null>(null);

  readonly placeholderSlots = [0, 1, 2, 3];

  getMainRoomImage(room: RoomDto): RoomImageDto | undefined {
    const images = this.getImages(room);
    return images.find((img) =>
      Boolean(img.isMain ?? (img as unknown as { IsMain?: boolean }).IsMain),
    );
  }

  mainImage = computed<string | null>(() => {
    const currentRoom = this.room();
    if (!currentRoom) {
      return null;
    }

    const images = this.getImages(currentRoom);
    if (!images.length) {
      return null;
    }

    return this.getMainRoomImage(currentRoom)?.url ?? images[0]?.url ?? null;
  });

  sideImages = computed<RoomImageDto[]>(() => {
    const currentRoom = this.room();
    if (!currentRoom) {
      return [];
    }

    const images = this.getImages(currentRoom);
    if (!images.length) {
      return [];
    }

    const mainRoomImage = this.getMainRoomImage(currentRoom);
    const primaryUrl = mainRoomImage?.url ?? this.mainImage();
    let skippedMain = false;

    const remaining = images.filter((img) => {
      if (!skippedMain && primaryUrl && img.url === primaryUrl) {
        skippedMain = true;
        return false;
      }
      return true;
    });

    return remaining.slice(0, 4);
  });

  ngOnInit(): void {
    this.route.paramMap.subscribe((params) => {
      const rawHotelId = params.get('hotelId');
      const rawRoomId = params.get('roomId') ?? params.get('id');

      const parsedHotelId = rawHotelId ? Number(rawHotelId) : null;
      const parsedRoomId = rawRoomId ? Number(rawRoomId) : null;

      if (
        parsedHotelId === null ||
        Number.isNaN(parsedHotelId) ||
        parsedHotelId <= 0 ||
        parsedRoomId === null ||
        Number.isNaN(parsedRoomId) ||
        parsedRoomId <= 0
      ) {
        this.hotelId.set(parsedHotelId && parsedHotelId > 0 ? parsedHotelId : null);
        this.roomId.set(null);
        this.room.set(null);
        this.errorMessage.set('Invalid room or hotel identifier.');
        return;
      }

      this.hotelId.set(parsedHotelId);
      this.roomId.set(parsedRoomId);
      this.fetchRoom(parsedHotelId, parsedRoomId);
    });
  }

  private fetchRoom(hotelId: number, roomId: number): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.roomService.getRoomById(hotelId, roomId).subscribe({
      next: (response: CommonResponse<RoomDto> | RoomDto) => {
        const resolvedRoom = this.unwrapRoom(response);
        if (!resolvedRoom) {
          this.room.set(null);
          this.errorMessage.set('Room not found.');
        } else {
          this.room.set({
            ...resolvedRoom,
            hotelId: resolvedRoom.hotelId ?? hotelId,
          });
        }
        this.loading.set(false);
      },
      error: () => {
        this.room.set(null);
        this.errorMessage.set('Unable to load room details.');
        this.loading.set(false);
      },
    });
  }

  private unwrapRoom(response: CommonResponse<RoomDto> | RoomDto | null | undefined): RoomDto | null {
    if (!response) {
      return null;
    }

    if ('result' in response && response.result) {
      return response.result;
    }

    if ('id' in response || 'name' in response) {
      return response as RoomDto;
    }

    return null;
  }

  private getImages(room: RoomDto): RoomImageDto[] {
    const rawImages =
      room.roomImages ??
      (room as RoomDto & { RoomImages?: RoomImageDto[]; images?: RoomImageDto[] }).RoomImages ??
      (room as RoomDto & { RoomImages?: RoomImageDto[]; images?: RoomImageDto[] }).images ??
      [];
    return Array.isArray(rawImages) ? rawImages : [];
  }
}