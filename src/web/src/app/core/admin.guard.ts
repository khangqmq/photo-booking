import { inject } from '@angular/core';
import {CanActivateFn, Router} from '@angular/router';
import {catchError, map, of, switchMap} from 'rxjs';
import { AuthService } from './auth.service';

export const adminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  return auth.me().pipe(
    // Lấy CSRF token sau khi xác minh đăng nhập.
    switchMap(() => auth.csrf()),

    map(() => true),

    catchError(() =>
      of(router.createUrlTree(['/admin/login']))
    )
  );
};