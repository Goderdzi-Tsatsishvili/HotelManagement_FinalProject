import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { finalize } from 'rxjs';
import { HotelDto, PagedRequestDto } from '../../hotels/models/hotel.models';
import { HotelService } from '../../hotels/services/hotel.service';
import { CreateRoomDto } from '../models/room.models';
import { RoomService } from '../services/room.service';

@Component({
  selector: 'app-create-room',
  standalone: true,
  imports: [ReactiveFormsModule],
  templateUrl: './createRoom.html',
  styleUrls: ['./createRoom.scss'],
})
export class CreateRoomComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly roomService = inject(RoomService);
  private readonly hotelService = inject(HotelService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly routeHotelId = signal<string | number | null>(null);
  readonly hotels = signal<HotelDto[]>([]);
  readonly isLoadingHotels = signal(false);

  readonly selectedFiles = signal<File[]>([]);
  readonly mainImageIndex = signal<number | null>(null);
  readonly isSubmitting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  readonly roomForm = this.fb.group({
    hotelId: this.fb.control<number | string | null>(null, { validators: [Validators.required] }),
    name: this.fb.nonNullable.control('', {
      validators: [Validators.required, Validators.minLength(2)],
    }),
    price: this.fb.nonNullable.control(0, {
      validators: [Validators.required, Validators.min(0)],
    }),
    description: this.fb.nonNullable.control('', {
      validators: [Validators.required],
    }),
  });

  ngOnInit(): void {
    this.route.paramMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        const id = params.get('hotelId');
        if (id && id.trim().length > 0) {
          this.routeHotelId.set(id.trim());
          this.roomForm.controls.hotelId.setValue(id.trim());
        } else {
          this.routeHotelId.set(null);
          this.loadHotels();
        }
      });
  }

  private loadHotels(): void {
    this.isLoadingHotels.set(true);

    const pagedRequest: PagedRequestDto = {
      pageNumber: 1,
      pageSize: 100,
    };

    this.hotelService
      .getAllHotels(pagedRequest)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.isLoadingHotels.set(false)),
      )
      .subscribe({
        next: (res) => {
          const payload = res.result as
            | HotelDto[]
            | { items?: HotelDto[]; data?: HotelDto[]; results?: HotelDto[] }
            | null
            | undefined;

          const list = Array.isArray(payload)
            ? payload
            : payload?.items ?? payload?.data ?? payload?.results ?? [];

          if (res.isSuccess) {
            this.hotels.set(list);
          } else {
            this.errorMessage.set(res.message || 'Failed to load hotels.');
          }
        },
        error: () => {
          this.errorMessage.set('Failed to load hotels.');
        },
      });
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
    this.errorMessage.set(null);
    this.successMessage.set(null);

    if (this.roomForm.invalid) {
      this.roomForm.markAllAsTouched();
      return;
    }

    const raw = this.roomForm.getRawValue();
    const targetHotelId = raw.hotelId ?? this.routeHotelId();

    if (!targetHotelId) {
      this.errorMessage.set('Please select a hotel.');
      return;
    }

    const dto: CreateRoomDto = {
      name: raw.name.trim(),
      description: raw.description.trim(),
      price: raw.price,
      roomImages: this.selectedFiles(),
      mainImageIndex: this.mainImageIndex(),
    };

    this.isSubmitting.set(true);

    this.roomService
      .createRoom(targetHotelId, dto)
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: (res) => {
          if (!res.isSuccess) {
            this.errorMessage.set(res.message || 'Failed to create room.');
            return;
          }

          this.successMessage.set(res.message || 'Room created successfully.');
          this.roomForm.reset({
            hotelId: this.routeHotelId(),
            name: '',
            price: 0,
            description: '',
          });
          this.selectedFiles.set([]);
          this.mainImageIndex.set(null);
        },
        error: (err) => {
          const backendMsg =
            err?.error?.message ||
            err?.error?.title ||
            'An error occurred while creating the room.';
          this.errorMessage.set(backendMsg);
        },
      });
  }

  onCancel(): void {
    const targetHotelId = this.roomForm.controls.hotelId.value ?? this.routeHotelId();
    if (targetHotelId) {
      void this.router.navigate(['/hotels', targetHotelId]);
    } else {
      void this.router.navigate(['/hotels']);
    }
  }
}