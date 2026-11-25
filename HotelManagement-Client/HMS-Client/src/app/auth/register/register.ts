import { Component, inject } from "@angular/core";
import { CommonModule } from "@angular/common";
import { FormsModule } from "@angular/forms";
import { Router, RouterLink } from "@angular/router";
import { AuthService } from "../services/auth.service";



@Component({
    selector: "app-register",
    standalone: true,
    imports: [CommonModule, FormsModule, RouterLink],
    templateUrl: "./register.html",
    styleUrls: ["register.scss"]
})

export class RegisterComponent {
    firstName = "";
    lastName = "";
    email = "";
    password = "";
    personalNumber = "";
    phoneNumber = "";
    showPassword = false;

    private authService = inject(AuthService);
    private router = inject(Router);

    togglePasswordVisibility(): void {
        this.showPassword = !this.showPassword;
    }

    handleRegister(event: Event): void {
        event.preventDefault();

        const data = {
            firstName: this.firstName,
            lastName: this.lastName,
            email: this.email,
            password: this.password,
            personalNumber: this.personalNumber,
            phoneNumber: this.phoneNumber
        };

        this.authService.registerGuest(data).subscribe({
            next: (resp) => {
                if(resp.httpStatusCode === 201){
                    localStorage.setItem("pending_confirmation_email", data.email)
                    this.router.navigate(["/confirm-account"]);
                } else {
                    console.warn("Unexpected Error ", resp.httpStatusCode);
                }
            },
            error: (error) => {
                console.error("Registration failed: ", error);
            }
        })
    }
}