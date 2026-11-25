import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.isAdmin()) {
    return true;
  }

  if(authService.isManager()){
    return true;
  }

  const target = authService.isAuthenticated?.() ? '/hotels' : '/login';
  return router.createUrlTree([target]);
};