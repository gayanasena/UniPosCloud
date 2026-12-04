import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.accessToken();
  const authed = token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;

  return next(authed).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401 || request.url.includes('/api/v1/auth/') || !auth.refreshToken()) {
        return throwError(() => error);
      }
      return auth.refresh().pipe(
        switchMap(session => next(request.clone({ setHeaders: { Authorization: `Bearer ${session.accessToken}` } }))),
        catchError(refreshError => {
          auth.clear();
          void router.navigate(['/login']);
          return throwError(() => refreshError);
        })
      );
    })
  );
};
