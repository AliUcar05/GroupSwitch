import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

export const coordinatorGuard: CanActivateFn = () => {

  const router = inject(Router);
  const token = sessionStorage.getItem('token');

  if (!token) {
    return router.createUrlTree(['/login']);
  }

  try {
    const payload = JSON.parse(
      atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))
    );

    const role = payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];

    if (payload.exp && payload.exp <= Date.now() / 1000) {
      return router.createUrlTree(['/login']);
    }

    if (role === 'Coordinator') {
      return true;
    }

    return router.createUrlTree(['/home']);

  } catch {
    return router.createUrlTree(['/login']);
  }
};
