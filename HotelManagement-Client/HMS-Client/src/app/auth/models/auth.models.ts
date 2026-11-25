export interface CommonResponse<T = unknown> {
    message: string;
    isSuccess: boolean;
    httpStatusCode: number;
    result?: T;
}

export interface LoginRequest {
    email: string;
    password: string;
}

export interface RegisterRequest {
    firstName: string;
    lastName: string;
    email: string;
    password: string;
    personalNumber: string;
    phoneNumber: string;
}

export interface EmailConfirmationRequest {
    email: string;
    otp: string;
}

export interface PasswordResetRequest {
    email: string;
    otp: string;
    newPassword: string;
    confirmPassword?: string;
}