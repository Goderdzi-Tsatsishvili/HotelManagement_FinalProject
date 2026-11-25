import { CommonModule } from '@angular/common';
import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { HotelService } from '../services/hotel.service';
import { HotelImageDto } from '../models/hotel.models';

@Component({
  selector: 'app-edit-hotel',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './hotelUpdate.html',
  styleUrl: './hotelUpdate.scss',
})
export class EditHotel implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly hotelService = inject(HotelService);
  private readonly destroyRef = inject(DestroyRef);

  hotelId = signal<number | null>(null);
  hotelName = signal<string>('');
  existingImages = signal<HotelImageDto[]>([]);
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
    description: this.fb.nonNullable.control('', [Validators.required]),
    country: this.fb.nonNullable.control('', [Validators.required]),
    city: this.fb.nonNullable.control('', [Validators.required]),
    address: this.fb.nonNullable.control('', [Validators.required]),
    rating: this.fb.control<number | null>(null, [Validators.min(0), Validators.max(5)]),
  });

  ngOnInit(): void {
    const idParam = this.route.snapshot.paramMap.get('hotelId');
    const parsedId = Number(idParam);

    if (!idParam || Number.isNaN(parsedId) || parsedId <= 0) {
      this.loading.set(false);
      this.loadError.set('Invalid hotel ID.');
      return;
    }

    this.hotelId.set(parsedId);
    this.loadHotel(parsedId);
  }

  reloadHotel(): void {
    const id = this.hotelId();
    if (id !== null) {
      this.loadHotel(id);
    }
  }

  private loadHotel(id: number): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.imageIdsToDelete.set([]);
    this.selectedFiles.set([]);
    this.mainImageIndex.set(null);

    this.hotelService
      .getHotel(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          const hotel = response.result;

          if (!hotel) {
            this.loadError.set('Hotel not found.');
            this.loading.set(false);
            return;
          }

          this.hotelName.set(hotel.name);
          this.existingImages.set(hotel.hotelImages ?? []);
          this.editForm.patchValue({
            name: hotel.name,
            description: hotel.description,
            country: hotel.country,
            city: hotel.city,
            address: hotel.address,
            rating: hotel.rating ?? null,
          });
          this.loading.set(false);
        },
        error: () => {
          this.loadError.set('Failed to load hotel details.');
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
    const existingKeys = new Set(current.map((f) => `${f.name}_${f.size}_${f.lastModified}`));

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

    const id = this.hotelId();
    if (id === null) {
      return;
    }

    this.submitting.set(true);
    const raw = this.editForm.getRawValue();

    const formData = new FormData();
    formData.append('Name', raw.name.trim());
    formData.append('Description', raw.description.trim());
    formData.append('Address', raw.address.trim());

    if (raw.rating !== null && raw.rating !== undefined) {
      formData.append('Rating', String(raw.rating));
    }

    const files = this.selectedFiles();
    const hasMainSelected = this.mainImageIndex() !== null;
    formData.append('IsMainHotelImage', String(hasMainSelected));

    for (const file of files) {
      formData.append('HotelImages', file, file.name);
    }

    this.hotelService
      .updateHotel(id, formData, this.imageIdsToDelete())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.submitSuccess.set('Hotel updated successfully.');
          void this.router.navigate(['/hotels']);
        },
        error: (err) => {
          this.submitting.set(false);
          this.submitError.set(
            err?.error?.message || 'Failed to update hotel. Please try again.',
          );
        },
      });
  }

  cancel(): void {
    void this.router.navigate(['/hotels']);
  }
}