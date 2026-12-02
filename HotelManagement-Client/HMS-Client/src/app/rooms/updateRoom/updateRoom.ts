import { CommonModule } from '@angular/common';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { RoomService } from '../services/room.service';
import { CommonResponse, RoomDto, RoomImageDto } from '../models/room.models';

@Component({
  selector: 'app-update-room',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './updateRoom.html',
  styleUrl: './updateRoom.scss',
})
export class UpdateRoom implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly roomService = inject(RoomService);
  private readonly destroyRef = inject(DestroyRef);

  hotelId = signal<number | null>(null);
  roomId = signal<number | null>(null);
  roomName = signal<string>('');
  existingImages = signal<RoomImageDto[]>([]);
  readonly imageIdsToDelete = signal<Array<string | number>>([]);

  readonly selectedFiles = signal<File[]>([]);
  readonly mainImageIndex = signal<number | null>(null);

  loading = signal<boolean>(true);
  submitting = signal<boolean>(false);
  loadError = signal<string | null>(null);
  submitError = signal<string | null>(null);
  submitSuccess = signal<string | null>(null);

  editForm = this.fb.group({
    name: this.fb.nonNullable.control('', [Validators.required]),
    pricePerNight: this.fb.control<number | null>(null, [Validators.min(0)]),
    description: this.fb.nonNullable.control('', [Validators.required]),
  });

  ngOnInit(): void {
    const hotelIdParam = this.route.snapshot.paramMap.get('hotelId');
    const roomIdParam = this.route.snapshot.paramMap.get('roomId');

    const parsedHotelId = Number(hotelIdParam);
    const parsedRoomId = Number(roomIdParam);

    if (
      !hotelIdParam ||
      Number.isNaN(parsedHotelId) ||
      parsedHotelId <= 0 ||
      !roomIdParam ||
      Number.isNaN(parsedRoomId) ||
      parsedRoomId <= 0
    ) {
      this.loading.set(false);
      this.loadError.set('Invalid hotel or room ID.');
      return;
    }

    this.hotelId.set(parsedHotelId);
    this.roomId.set(parsedRoomId);
    this.loadRoom(parsedHotelId, parsedRoomId);
  }

  reloadRoom(): void {
    const hId = this.hotelId();
    const rId = this.roomId();
    if (hId !== null && rId !== null) {
      this.loadRoom(hId, rId);
    }
  }

  private loadRoom(hotelId: number, roomId: number): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.imageIdsToDelete.set([]);
    this.selectedFiles.set([]);
    this.mainImageIndex.set(null);

    this.roomService
      .getRoomById(hotelId, roomId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response: CommonResponse<RoomDto> | RoomDto) => {
          const room =
            response && typeof response === 'object' && 'result' in response
              ? (response.result as RoomDto | null | undefined)
              : (response as RoomDto | null | undefined);

          if (!room) {
            this.loadError.set('Room not found.');
            this.loading.set(false);
            return;
          }

          const roomWithExtras = room as RoomDto & {
            pricePerNight?: number | null;
            roomImages?: RoomImageDto[];
            images?: RoomImageDto[];
          };

          const resolvedName = roomWithExtras.name ?? '';
          const resolvedPrice =
            roomWithExtras.pricePerNight ?? roomWithExtras.price ?? null;
          const resolvedDescription = roomWithExtras.description ?? '';
          const resolvedImages =
            roomWithExtras.roomImages ?? roomWithExtras.images ?? [];

          this.roomName.set(resolvedName);
          this.existingImages.set(resolvedImages);
          this.editForm.patchValue({
            name: resolvedName,
            pricePerNight: resolvedPrice,
            description: resolvedDescription,
          });
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set('Failed to load room details.');
          this.loading.set(false);
        },
      });
  }

  isImageMarkedForDelete(imageId: string | number | null | undefined): boolean {
    if (imageId === null || imageId === undefined) return false;
    return this.imageIdsToDelete().some((id) => String(id) === String(imageId));
  }

  toggleDeleteImage(imageId: string | number | null | undefined): void {
    if (imageId === null || imageId === undefined) return;

    this.imageIdsToDelete.update((current) => {
      const exists = current.some((id) => String(id) === String(imageId));
      if (exists) {
        return current.filter((id) => String(id) !== String(imageId));
      }
      return [...current, imageId];
    });
  }

  toggleMainImage(index: number, event: Event): void {
    event.preventDefault();
    if (index < 0 || index >= this.selectedFiles().length) return;
    this.mainImageIndex.update((current) => (current === index ? null : index));
  }

  onFilesSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const incoming = input.files ? Array.from(input.files) : [];
    if (incoming.length === 0) return;

    const current = this.selectedFiles();
    const existingKeys = new Set(
      current.map((f) => `${f.name}_${f.size}_${f.lastModified}`),
    );

    const uniqueNew = incoming.filter(
      (f) => !existingKeys.has(`${f.name}_${f.size}_${f.lastModified}`),
    );

    const merged = [...current, ...uniqueNew];
    this.selectedFiles.set(merged);

    if (merged.length > 0 && this.mainImageIndex() === null) {
      this.mainImageIndex.set(0);
    }

    input.value = '';
  }

  setMainImage(index: number): void {
    if (index >= 0 && index < this.selectedFiles().length) {
      this.mainImageIndex.set(index);
    }
  }

  removeFile(index: number): void {
    const updated = this.selectedFiles().filter((_, i) => i !== index);
    this.selectedFiles.set(updated);

    if (updated.length === 0) {
      this.mainImageIndex.set(null);
      return;
    }

    const currentMain = this.mainImageIndex();
    if (currentMain === null) return;

    if (index === currentMain) {
      this.mainImageIndex.set(0);
    } else if (index < currentMain) {
      this.mainImageIndex.set(currentMain - 1);
    }
  }

  onSubmit(): void {
    this.submitError.set(null);
    this.submitSuccess.set(null);

    if (this.editForm.invalid) {
      this.editForm.markAllAsTouched();
      return;
    }

    const hId = this.hotelId();
    const rId = this.roomId();
    if (hId === null || rId === null) {
      return;
    }

    this.submitting.set(true);
    const raw = this.editForm.getRawValue();

    const formData = new FormData();
    formData.append('Name', raw.name.trim());
    formData.append('Description', raw.description.trim());

    if (raw.pricePerNight !== null && raw.pricePerNight !== undefined) {
      formData.append('PricePerNight', String(raw.pricePerNight));
      formData.append('Price', String(raw.pricePerNight));
    }

    const files = this.selectedFiles();
    const hasMainSelected = this.mainImageIndex() !== null;
    formData.append('IsMainRoomImage', String(hasMainSelected));

    for (const file of files) {
      formData.append('RoomImages', file, file.name);
    }

    this.roomService
      .updateRoom(hId, rId, formData, this.imageIdsToDelete())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.submitSuccess.set('Room updated successfully.');
          void this.router.navigate(['/hotels', hId, 'rooms']);
        },
        error: (err) => {
          this.submitting.set(false);
          this.submitError.set(
            err?.error?.message || 'Failed to update room. Please try again.',
          );
        },
      });
  }

  cancel(): void {
    const hId = this.hotelId();
    if (hId !== null) {
      void this.router.navigate(['/hotels', hId, 'rooms']);
    } else {
      void this.router.navigate(['/hotels']);
    }
  }
}