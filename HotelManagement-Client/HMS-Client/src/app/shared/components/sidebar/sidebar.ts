import { Component, DestroyRef, computed, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService } from '../../../auth/services/auth.service';

export type SidebarIconName =
  | 'grid'
  | 'journal'
  | 'calendar'
  | 'star'
  | 'building-add'
  | 'door-open';

export interface SidebarNavItem {
  label: string;
  route: string;
  icon: SidebarIconName;
  exact?: boolean;
  requiresAuth?: boolean;
  roles?: string[];
}

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive],
  templateUrl: './sidebar.html',
  styleUrls: ['./sidebar.scss'],
})
export class SidebarComponent {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly isAuthenticated = this.authService.isAuthenticated;

  readonly isLoggedIn = computed(
    () => this.isAuthenticated() && this.authService.hasStoredAccessToken(),
  );

  private readonly navItems: SidebarNavItem[] = [
    { label: 'Dashboard', route: '/dashboard', icon: 'grid', exact: false },
    { label: 'Book a Hotel', route: '/hotels', icon: 'journal', exact: true },
    { label: 'My Reservations', route: '/hotels/reservations', icon: 'calendar' },
    { label: 'My Reviews', route: '/reviews', icon: 'star' },
    {
      label: 'Create Hotel',
      route: '/admin/hotels/create',
      icon: 'building-add',
      roles: ['Admin'],
    },
    {
      label: 'Create Room',
      route: '/admin/rooms/create',
      icon: 'door-open',
      roles: ['Admin'],
    },
  ];

  readonly visibleNavItems = computed<SidebarNavItem[]>(() => {
    const loggedIn = this.isLoggedIn();
    const userRoles = this.authService.roles().map((r) => r.toLowerCase());

    return this.navItems.filter((item) => {
      if (item.requiresAuth && !loggedIn) {
        return false;
      }

      if (item.roles && item.roles.length > 0) {
        if (!loggedIn) {
          return false;
        }
        const allowed = item.roles.some((reqRole) => userRoles.includes(reqRole.toLowerCase()));
        if (!allowed) {
          return false;
        }
      }

      return true;
    });
  });

  handleLogout(): void {
    this.authService
      .logout()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.authService.checkIsAuthenticated();
        },
        error: () => {
          this.authService.checkIsAuthenticated();
        },
      });
  }
}
