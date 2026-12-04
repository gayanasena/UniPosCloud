import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { allows, firstPath } from './access';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return auth.accessToken() ? true : router.createUrlTree(['/login']);
};

export function permissionGuard(...codes: string[]): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    const permissions = auth.user()?.permissions ?? [];
    if (allows(permissions, codes)) return true;
    return router.createUrlTree([firstPath(permissions)]);
  };
}
