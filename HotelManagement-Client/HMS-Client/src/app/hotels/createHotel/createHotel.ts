import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { finalize } from 'rxjs';
import { CreateHotelDto } from '../models/hotel.models';
import { HotelService } from '../services/hotel.service';

@Component({
  selector: 'app-create-hotel',
  standalone: true,
  imports: [ReactiveFormsModule],
  templateUrl: './createHotel.html',
  styleUrls: ['./createHotel.scss'],
})
export class CreateHotelComponent {
  private readonly fb = inject(FormBuilder);
  private readonly hotelService = inject(HotelService);
  private readonly router = inject(Router);

  readonly selectedFiles = signal<File[]>([]);
  readonly mainImageIndex = signal<number | null>(null);
  readonly isSubmitting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  readonly hotelForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
    rating: [4, [Validators.required, Validators.min(0), Validators.max(5)]],
    description: ['', [Validators.required]],
    country: ['', [Validators.required]],
    city: ['', [Validators.required]],
    address: ['', [Validators.required]],
  });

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

    if (this.hotelForm.invalid) {
      this.hotelForm.markAllAsTouched();
      return;
    }

    const raw = this.hotelForm.getRawValue();
    const dto: CreateHotelDto = {
      name: raw.name.trim(),
      description: raw.description.trim(),
      rating: raw.rating,
      country: raw.country.trim(),
      city: raw.city.trim(),
      address: raw.address.trim(),
      hotelImages: this.selectedFiles(),
      mainImageIndex: this.mainImageIndex(),
    };

    this.isSubmitting.set(true);

    this.hotelService
      .createHotel(dto)
      .pipe(finalize(() => this.isSubmitting.set(false)))
      .subscribe({
        next: (res) => {
          if (!res.isSuccess) {
            this.errorMessage.set(res.message || 'Failed to create hotel.');
            return;
          }

          this.successMessage.set(res.message || 'Hotel created successfully.');
          this.hotelForm.reset({
            name: '',
            rating: 4,
            description: '',
            country: '',
            city: '',
            address: '',
          });
          this.selectedFiles.set([]);
          this.mainImageIndex.set(null);
        },
        error: (err) => {
          const backendMsg =
            err?.error?.message ||
            err?.error?.title ||
            'An error occurred while creating the hotel.';
          this.errorMessage.set(backendMsg);
        },
      });
  }

  onCancel(): void {
    void this.router.navigate(['/hotels']);
  }
}