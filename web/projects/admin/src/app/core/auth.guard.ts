import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { allows, firstPath, isOwner, usesAdmin } from './access';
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
    const user = auth.user();
    const permissions = user?.permissions ?? [];
    if (allows(permissions, codes)) return true;
    return router.createUrlTree([firstPath(permissions, user?.roles)]);
  };
}

export const ownerGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.user();
  if (isOwner(user?.roles)) return true;
  return router.createUrlTree([firstPath(user?.permissions ?? [], user?.roles)]);
};

export const adminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.user();
  if (!auth.accessToken()) return router.createUrlTree(['/login']);
  if (usesAdmin(user?.permissions ?? [], user?.roles)) return true;
  window.location.href = 'http://localhost:4200';
  return false;
};
