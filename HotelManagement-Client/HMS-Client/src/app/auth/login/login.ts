import { Component, inject } from "@angular/core";
import { CommonModule } from "@angular/common";
import { FormsModule, NgForm } from "@angular/forms";
import { HttpErrorResponse } from "@angular/common/http";
import { Router, RouterLink } from "@angular/router";
import { AuthService } from "../services/auth.service";

@Component({
    selector: "app-login",
    standalone: true,
    imports: [CommonModule, FormsModule, RouterLink],
    templateUrl: "./login.html",
    styleUrls: ["./login.scss"]
})
export class LoginComponent {
    email = "";
    password = "";
    showPassword = false;
    isSubmitting = false;
    submitted = false;
    errorMessage: string | null = null;

    private authService = inject(AuthService);
    private router = inject(Router);

    clearError(): void {
        if (this.errorMessage) {
            this.errorMessage = null;
        }
    }

    togglePasswordVisibility(): void {
        this.showPassword = !this.showPassword;
    }

    handleLogin(eventOrForm?: Event | NgForm): void {
        if (eventOrForm && "preventDefault" in eventOrForm) {
            eventOrForm.preventDefault();
        }

        const form = eventOrForm && "invalid" in eventOrForm ? eventOrForm : null;
        this.submitted = true;
        this.errorMessage = null;

        if (form?.invalid) {
            form.control.markAllAsTouched();
            this.errorMessage = "Please fix the highlighted fields before logging in.";
            return;
        }

        if (!this.email.trim() || !this.password) {
            this.errorMessage = "Email and password are required.";
            return;
        }

        this.isSubmitting = true;

        const credentials = {
            email: this.email.trim(),
            password: this.password
        };

        this.authService.login(credentials).subscribe({
            next: (resp) => {
                this.isSubmitting = false;
                if (resp && resp.result) {
                    this.router.navigate(["/dashboard"]);
                } else {
                    this.errorMessage = "Unexpected response from server. Please try again.";
                }
            },
            error: (error: unknown) => {
                this.isSubmitting = false;
                console.error("Login failed: ", error);
                this.errorMessage = this.extractApiErrorMessage(error);
            }
        });
    }

    private extractApiErrorMessage(err: unknown): string {
        if (err instanceof HttpErrorResponse) {
            if (err.status === 0) {
                return "Unable to reach the server. Please check your connection and try again.";
            }

            const body = err.error;
            if (typeof body === "string" && body.trim()) {
                return body.trim();
            }

            if (body && typeof body === "object") {
                const record = body as Record<string, unknown>;

                if (typeof record["message"] === "string" && record["message"].trim()) {
                    return record["message"].trim();
                }
                if (typeof record["Message"] === "string" && record["Message"].trim()) {
                    return record["Message"].trim();
                }

                if (record["errors"] && typeof record["errors"] === "object") {
                    const validationMessages = Object.values(
                        record["errors"] as Record<string, unknown>
                    )
                        .flatMap((v) => (Array.isArray(v) ? v : [v]))
                        .filter((msg): msg is string => typeof msg === "string" && msg.trim().length > 0);

                    if (validationMessages.length > 0) {
                        return validationMessages.join(" ");
                    }
                }

                if (typeof record["title"] === "string" && record["title"].trim()) {
                    return record["title"].trim();
                }
            }

            if (err.status === 401) {
                return "Invalid email or password.";
            }
        }

        return "Login failed. Please try again.";
    }
}