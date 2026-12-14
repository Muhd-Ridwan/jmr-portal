import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/')) return next(request);

  const auth = inject(AuthService);
  const send = () => {
    const token = auth.accessToken();
    return next(
      request.clone({
        withCredentials: true,
        setHeaders: token ? { Authorization: `Bearer ${token}` } : {},
      }),
    );
  };

  // The sign-in calls handle their own errors.
  if (request.url.startsWith('/api/auth/')) return send();

  return send().pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401) return throwError(() => error);

      return from(auth.renew()).pipe(
        switchMap((renewed) => (renewed ? send() : throwError(() => error))),
      );
    }),
  );
};
