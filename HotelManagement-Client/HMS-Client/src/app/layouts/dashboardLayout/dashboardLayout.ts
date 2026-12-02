import { Component } from "@angular/core";
import { RouterOutlet } from "@angular/router";
import { SidebarComponent } from "../../shared/components/sidebar/sidebar";

@Component({
    selector: "app-dashboard-layout",
    standalone: true,
    imports: [SidebarComponent, RouterOutlet],
    templateUrl: "./dashboardLayout.html",
    styleUrls: ["./dashboardLayout.scss"]
})

export class DashboardLayoutComponent {}