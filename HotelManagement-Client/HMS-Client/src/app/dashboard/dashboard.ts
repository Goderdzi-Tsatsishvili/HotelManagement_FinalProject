import { Component, inject, signal, OnInit } from "@angular/core";
import { Router, RouterLink } from "@angular/router";
import { HotelService } from "../hotels/services/hotel.service";

export interface HotelSummary {
  id: number | string;
  name: string;
  city: string;
  country: string;
  rating?: number | string;
}

@Component({
  selector: "app-dashboard",
  standalone: true,
  imports: [RouterLink],
  templateUrl: "./dashboard.html",
  styleUrl: "./dashboard.scss"
})
export class Dashboard implements OnInit {
  private router = inject(Router);
  private hotelService = inject(HotelService);

  loading = signal<boolean>(false);
  featuredHotels = signal<HotelSummary[]>([]);

  ngOnInit(): void {
    this.loadFeaturedHotels();
  }

  private loadFeaturedHotels(): void {
  this.loading.set(true);

  this.hotelService.getAllHotels({ pageNumber: 1, pageSize: 6 }).subscribe({
    next: (res) => {
      const payload = res?.result;
      const list = Array.isArray(payload)
        ? payload
        : payload?.items ?? payload?.data ?? [];

      this.featuredHotels.set(list);
      this.loading.set(false);
    },
    error: () => {
      this.featuredHotels.set([]);
      this.loading.set(false);
    }
  });
}

  goToHotels(): void {
    this.router.navigate(["/hotels"]);
  }

  goToReservations(): void {
    this.router.navigate(["/hotels/reservations"]);
  }

  goToHotelDetails(hotelId: number | string): void {
    this.router.navigate(["/hotels", hotelId]);
  }
}