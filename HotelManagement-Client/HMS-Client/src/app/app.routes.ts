import { Routes } from '@angular/router';
import { authGuard } from './auth/guards/auth.guard';

export const routes: Routes = [
    {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full'
    },
    {
        path: "login",
        loadComponent: () => import("./auth/login/login").then(m => m.LoginComponent)
    },
    {
        path: "register",
        loadComponent: () => import("./auth/register/register").then(m => m.RegisterComponent)
    },
    {
        path: "confirm-account",
        loadComponent: () => import("./auth/confirmAccount/confirmAccount").then(m => m.AccountConfirmComponent)
    },
    {
        path: "",
        loadComponent:() => import("./layouts/dashboardLayout/dashboardLayout").then(m => m.DashboardLayoutComponent),
        children: [
            {
                path: "dashboard",
                loadComponent: () => import("./dashboard/dashboard").then(m => m.Dashboard)
            },
            {
                path: "settings",
                loadComponent: () => import("./userSettings/settingsPage/settings").then(m => m.SettingsComponent)
            },
            {
                path: "hotels",
                loadComponent: () => import("./hotels/hotelList/hotelList").then(m => m.HotelList)
            },
            {
                path: "reviews",
                loadComponent: () => import("./reviews/getReviews/getReviews").then(m => m.GetReviews)
            },
            {
                path: "admin/hotels/create",
                loadComponent: () => import("./hotels/createHotel/createHotel").then(m => m.CreateHotelComponent),
                canActivate: [authGuard]
            },
            {
                path: "admin/hotels/:hotelId/edit",
                loadComponent: () => import("./hotels/hotelUpdate/hotelUpdate").then(m => m.EditHotel),
                canActivate: [authGuard]
            },
            {
                path: "admin/hotels/:hotelId/rooms/:roomId/edit",
                loadComponent: () => import("./rooms/updateRoom/updateRoom").then(m => m.UpdateRoom),
                canActivate: [authGuard]
            },
            {
                path: "admin/rooms/create",
                loadComponent: () => import("./rooms/createRoom/createRoom").then(m => m.CreateRoomComponent),
                canActivate: [authGuard]
            },
            {
                path: "hotels/reservations",
                loadComponent: () => import("./reservations/reservationRetrieval/getReservations").then(m => m.Reservations)
            },
            {
                path: "hotels/:hotelId",
                loadComponent: () => import("./hotels/hotelDetails/hotelDetails").then(m => m.HotelDetails)
            },
            {
                path: "hotels/:hotelId/rooms",
                loadComponent: () => import("./rooms/roomList/roomList").then(m => m.RoomList)
            },
            {
                path: "hotels/:hotelId/rooms/:roomId",
                loadComponent: () => import("./rooms/roomDetails/roomDetails").then(m => m.RoomDetails)
            },
            {
                path: "hotels/:hotelId/rooms/:roomId/reserve",
                loadComponent: () => import("./reservations/reservationCreation/createReservation").then(m => m.CreateReservation)
            }
        ]
    }
];
