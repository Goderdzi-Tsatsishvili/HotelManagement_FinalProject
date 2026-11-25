import { Component, DestroyRef, OnInit, inject } from "@angular/core";
import { takeUntilDestroyed } from "@angular/core/rxjs-interop";
import { CommonModule } from "@angular/common";
import { FormsModule } from "@angular/forms";
import { ActivatedRoute, Router, RouterLink } from "@angular/router";
import { finalize } from "rxjs";
import { AuthService } from "../services/auth.service";
import { EmailConfirmationRequest } from "../models/auth.models";

const OTP_LENGTH = 6;
const PENDING_CONFIRMATION_EMAIL_KEY = "pending_confirmation_email";

@Component({
  selector: "app-account-confirm",
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: "./confirmAccount.html",
  styleUrls: ["./confirmAccount.scss"]
})
export class AccountConfirmComponent implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  email = "";
  otp = "";

  isSubmitting = false;
  isResending = false;
  errorMessage: string | null = null;
  statusMessage: string | null = null;

  ngOnInit(): void {
    const storageEmail = localStorage.getItem(PENDING_CONFIRMATION_EMAIL_KEY)?.trim() ?? "";
    const stateEmail =
      typeof history.state?.email === "string" ? history.state.email.trim() : "";
    const queryEmail = this.route.snapshot.queryParamMap.get("email")?.trim() ?? "";

    this.email = storageEmail || stateEmail || queryEmail;

    if (this.email && !storageEmail) {
      localStorage.setItem(PENDING_CONFIRMATION_EMAIL_KEY, this.email);
    }
  }

  onOtpChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digitsOnly = input.value.replace(/\D/g, "").slice(0, OTP_LENGTH);
    this.otp = digitsOnly;
    input.value = digitsOnly;
  }

  handleEmailSend(): void {
    if (this.isSubmitting) {
      return;
    }

    this.clearMessages();

    const targetEmail =
      this.email || localStorage.getItem(PENDING_CONFIRMATION_EMAIL_KEY)?.trim() || "";

    if (!targetEmail) {
      this.errorMessage = "Missing email address. Please register again to receive a code.";
      return;
    }

    if (this.otp.length !== OTP_LENGTH) {
      this.errorMessage = `Please enter the ${OTP_LENGTH}-digit code.`;
      return;
    }

    this.email = targetEmail;
    this.isSubmitting = true;

    const payload: EmailConfirmationRequest = {
      email: targetEmail,
      otp: this.otp
    };

    this.authService
      .confirmEmail(payload)
      .pipe(
        finalize(() => {
          this.isSubmitting = false;
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (resp) => {
          if (resp?.isSuccess) {
            localStorage.removeItem(PENDING_CONFIRMATION_EMAIL_KEY);
            this.statusMessage = resp.message || "Email confirmed successfully!";
            void this.router.navigate(["/login"]);
          } else {
            this.errorMessage = resp?.message || "Invalid or expired verification code.";
          }
        },
        error: (err) => {
          this.errorMessage =
            err?.error?.message || "Failed to confirm email. Please try again.";
        }
      });
  }

  handleResendCode(): void {
    if (this.isResending) {
      return;
    }

    this.clearMessages();

    const targetEmail =
      this.email || localStorage.getItem(PENDING_CONFIRMATION_EMAIL_KEY)?.trim() || "";

    if (!targetEmail) {
      this.errorMessage = "Missing email address to resend code.";
      return;
    }

    this.email = targetEmail;
    this.isResending = true;

    this.authService
      .requestEmailConfirmation(targetEmail)
      .pipe(
        finalize(() => {
          this.isResending = false;
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (resp) => {
          if (resp?.isSuccess) {
            this.statusMessage = resp.message || "A new 6-digit code has been sent.";
          } else {
            this.errorMessage = resp?.message || "Could not resend code.";
          }
        },
        error: (err) => {
          this.errorMessage =
            err?.error?.message || "Failed to resend code. Please try again.";
        }
      });
  }

  private clearMessages(): void {
    this.errorMessage = null;
    this.statusMessage = null;
  }
}