import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { tap } from 'rxjs';

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);

  return next(req).pipe(
    tap({
      error: (e: HttpErrorResponse) => {
        if (e.status >= 500) {
          console.error('API error', e.status, req.url);
        }
        if (e.status === 401 && req.url.startsWith('/api/admin')) {
          router.navigate(['/admin/login']);
        }
      },
    }),
  );
};