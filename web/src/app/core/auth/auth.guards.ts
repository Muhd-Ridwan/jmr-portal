import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Portal } from './auth.model';
import { AuthService } from './auth.service';

export function signedInTo(portal: Portal): CanActivateFn {
  return async () => {
    const auth = inject(AuthService);
    const router = inject(Router);

    await auth.restore();
    const role = auth.user()?.role;
    const allowed =
      portal === 'admin' ? role === 'admin' || role === 'superadmin' : role === 'user';

    return allowed || router.createUrlTree([`/${portal}/sign-in`]);
  };
}

export const startPage: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  await auth.restore();
  const role = auth.user()?.role;

  if (role === 'admin' || role === 'superadmin') return router.createUrlTree(['/admin/dashboard']);
  if (role === 'user') return router.createUrlTree(['/home/my/dashboard']);

  const last = localStorage.getItem('portal') === 'admin' ? 'admin' : 'home';
  return router.createUrlTree([`/${last}/sign-in`]);
};
