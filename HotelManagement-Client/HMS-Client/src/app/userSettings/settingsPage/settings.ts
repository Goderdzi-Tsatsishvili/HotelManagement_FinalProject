import { Component, OnInit, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, NgForm } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { finalize } from 'rxjs';
import { SettingsService } from '../services/settings.service';
import { UserForGetting } from '../models/settings.models';

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './settings.html',
  styleUrls: ['./settings.scss'],
})
export class SettingsComponent implements OnInit {
  private readonly settingsService = inject(SettingsService);

  user = signal<UserForGetting | null>(null);
  loadingProfile = signal<boolean>(false);
  profileError = signal<string | null>(null);

  otp = '';
  newPassword = '';
  confirmPassword = '';
  passwordSubmitted = signal<boolean>(false);
  changingPassword = signal<boolean>(false);
  passwordError = signal<string | null>(null);
  passwordSuccess = signal<string | null>(null);

  otpSending = signal<boolean>(false);
  otpError = signal<string | null>(null);
  otpSuccess = signal<string | null>(null);

  showPasswordForm = signal<boolean>(false);

  selectedPhotoFile = signal<File | null>(null);
  photoPreviewUrl = signal<string | null>(null);
  uploadingPhoto = signal<boolean>(false);
  photoError = signal<string | null>(null);
  photoSuccess = signal<string | null>(null);

  currentProfilePhotoUrl = computed(() => {
    const photos = this.user()?.userPhotos;
    if (!photos || photos.length === 0) return null;
    const latest = photos[photos.length - 1];
    return latest.url ?? null;
  });

  ngOnInit(): void {
    this.loadUserProfile();
  }

  loadUserProfile(): void {
    this.loadingProfile.set(true);
    this.profileError.set(null);

    this.settingsService
      .getCurrentUser()
      .pipe(finalize(() => this.loadingProfile.set(false)))
      .subscribe({
        next: (res) => {
          const profile = this.extractProfile(res);
          if (profile) {
            this.user.set(profile);
          } else {
            this.user.set(null);
            this.profileError.set('Could not parse profile data from server.');
          }
        },
        error: (err: unknown) => {
          this.user.set(null);
          this.profileError.set(
            this.extractApiErrorMessage(err, 'Failed to load account profile.'),
          );
        },
      });
  }

  openPasswordForm(): void {
    this.passwordError.set(null);
    this.passwordSuccess.set(null);
    this.otpError.set(null);
    this.otpSuccess.set(null);
    this.showPasswordForm.set(true);
  }

  closePasswordForm(form?: NgForm): void {
    this.showPasswordForm.set(false);
    this.otp = '';
    this.newPassword = '';
    this.confirmPassword = '';
    this.passwordSubmitted.set(false);
    this.passwordError.set(null);
    this.otpError.set(null);
    this.otpSuccess.set(null);
    form?.resetForm();
  }

  onPhotoSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    this.photoError.set(null);
    this.photoSuccess.set(null);

    if (!file) return;

    if (!file.type.startsWith('image/')) {
      this.photoError.set('Please select a valid image file (JPG, PNG, or WEBP).');
      input.value = '';
      return;
    }

    if (file.size > 5 * 1024 * 1024) {
      this.photoError.set('Image size must be 5 MB or less.');
      input.value = '';
      return;
    }

    this.selectedPhotoFile.set(file);

    const reader = new FileReader();
    reader.onload = () => this.photoPreviewUrl.set(reader.result as string);
    reader.readAsDataURL(file);
  }

  clearSelectedPhoto(input?: HTMLInputElement): void {
    this.selectedPhotoFile.set(null);
    this.photoPreviewUrl.set(null);
    this.photoError.set(null);
    if (input) input.value = '';
  }

  onUploadPhoto(input?: HTMLInputElement): void {
    const file = this.selectedPhotoFile();
    if (!file) return;

    this.uploadingPhoto.set(true);
    this.photoError.set(null);
    this.photoSuccess.set(null);

    this.settingsService
      .uploadProfilePhoto(file)
      .pipe(finalize(() => this.uploadingPhoto.set(false)))
      .subscribe({
        next: () => {
          this.photoSuccess.set('Profile picture updated successfully.');
          this.clearSelectedPhoto(input);
          this.loadUserProfile();
        },
        error: (err: unknown) => {
          this.photoError.set(
            this.extractApiErrorMessage(err, 'Failed to upload profile picture.'),
          );
        },
      });
  }

  clearPasswordMessages(): void {
    if (this.passwordError()) {
      this.passwordError.set(null);
    }
    if (this.passwordSuccess()) {
      this.passwordSuccess.set(null);
    }
  }

  onChangePassword(form: NgForm): void {
    this.passwordSubmitted.set(true);
    this.passwordError.set(null);
    this.passwordSuccess.set(null);

    if (form.invalid) {
      form.control.markAllAsTouched();
      this.passwordError.set(
        'Please fix the highlighted fields before resetting your password.',
      );
      return;
    }

    const email = (this.user()?.email ?? '').trim();
    if (!email) {
      this.passwordError.set(
        'No account email found. Please refresh your profile first.',
      );
      return;
    }

    if (this.newPassword !== this.confirmPassword) {
      this.passwordError.set(
        'New password and confirmation password do not match.',
      );
      return;
    }

    this.changingPassword.set(true);

    this.settingsService
      .changePassword({
        email,
        newPassword: this.newPassword,
        otp: this.otp.trim(),
      })
      .pipe(finalize(() => this.changingPassword.set(false)))
      .subscribe({
        next: (res) => {
          const body = res as Record<string, unknown> | null;
          const apiMessage =
            typeof body?.['message'] === 'string' && body['message'].trim()
              ? body['message'].trim()
              : 'Password reset successfully.';

          this.passwordSuccess.set(apiMessage);
          this.otp = '';
          this.newPassword = '';
          this.confirmPassword = '';
          this.passwordSubmitted.set(false);
          form.resetForm();
        },
        error: (err: unknown) => {
          this.passwordError.set(
            this.extractApiErrorMessage(err, 'Failed to reset password.'),
          );
        },
      });
  }

  onRequestPasswordResetOtp(targetEmail?: string): void {
    const email = (targetEmail ?? this.user()?.email ?? '').trim();
    this.otpError.set(null);
    this.otpSuccess.set(null);

    if (!email) {
      this.otpError.set('No email address found for your account.');
      return;
    }

    this.otpSending.set(true);

    this.settingsService
      .requestPasswordResetOtp(email)
      .pipe(finalize(() => this.otpSending.set(false)))
      .subscribe({
        next: (res) => {
          const body = res as Record<string, unknown> | null;
          const apiMessage =
            typeof body?.['message'] === 'string' && body['message'].trim()
              ? body['message'].trim()
              : `A one-time password has been sent to ${email}.`;

          this.otpSuccess.set(apiMessage);
        },
        error: (err: unknown) => {
          this.otpError.set(
            this.extractApiErrorMessage(err, 'Failed to send one-time password.'),
          );
        },
      });
  }

  private extractProfile(res: unknown): UserForGetting | null {
    if (!res || typeof res !== 'object') {
      return null;
    }

    const record = res as Record<string, unknown>;
    const candidate = (record['result'] ??
      record['data'] ??
      record) as UserForGetting | null;

    if (!candidate || typeof candidate !== 'object') {
      return null;
    }

    return candidate;
  }

  private extractApiErrorMessage(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      if (err.status === 0) {
        return 'Unable to reach the server. Please check your connection and try again.';
      }

      const body = err.error;
      if (typeof body === 'string' && body.trim()) {
        return body.trim();
      }

      if (body && typeof body === 'object') {
        const record = body as Record<string, unknown>;

        if (typeof record['message'] === 'string' && record['message'].trim()) {
          return record['message'].trim();
        }
        if (typeof record['Message'] === 'string' && record['Message'].trim()) {
          return record['Message'].trim();
        }

        if (record['errors'] && typeof record['errors'] === 'object') {
          const validationMessages = Object.values(
            record['errors'] as Record<string, unknown>,
          )
            .flatMap((v) => (Array.isArray(v) ? v : [v]))
            .filter(
              (msg): msg is string =>
                typeof msg === 'string' && msg.trim().length > 0,
            );

          if (validationMessages.length > 0) {
            return validationMessages.join(' ');
          }
        }

        if (typeof record['title'] === 'string' && record['title'].trim()) {
          return record['title'].trim();
        }
      }
    }

    return fallback;
  }
}