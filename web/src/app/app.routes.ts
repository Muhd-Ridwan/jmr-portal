import { Routes } from '@angular/router';
import { signedInTo, startPage } from './core/auth/auth.guards';

export const routes: Routes = [
  { path: '', pathMatch: 'full', canActivate: [startPage], children: [] },

  /**
   * PARENT SIDE
   */
  {
    path: 'home',
    children: [
      { path: '', redirectTo: 'sign-in', pathMatch: 'full' },
      {
        path: 'sign-in',
        loadComponent: () => import('./features/home/sign-in/sign-in').then((m) => m.SignIn),
      },
      {
        path: 'activate',
        loadComponent: () => import('./features/home/activate/activate').then((m) => m.Activate),
      },
      {
        path: 'my',
        canActivate: [signedInTo('home')],
        loadComponent: () =>
          import('./shared/layout/home-layout/home-layout').then((m) => m.HomeLayout),
        children: [
          {
            path: 'dashboard',
            loadComponent: () =>
              import('./features/home/dashboard/dashboard').then((m) => m.Dashboard),
          },
          {
            path: 'pay',
            loadComponent: () => import('./features/home/pay/pay').then((m) => m.Pay),
          },
          {
            path: 'payment-result',
            loadComponent: () =>
              import('./features/home/payment-result/payment-result').then((m) => m.PaymentResult),
          },
          {
            path: 'payments',
            loadComponent: () =>
              import('./features/home/payments/payments').then((m) => m.Payments),
          },
        ],
      },
    ],
  },

  /**
   * Admin Side
   */
  {
    path: 'admin',
    children: [
      { path: '', redirectTo: 'sign-in', pathMatch: 'full' },
      {
        path: 'sign-in',
        loadComponent: () => import('./features/admin/sign-in/sign-in').then((m) => m.SignIn),
      },
      {
        path: '',
        canActivate: [signedInTo('admin')],
        loadComponent: () =>
          import('./shared/layout/admin-layout/admin-layout').then((m) => m.AdminLayout),
        children: [
          {
            path: 'dashboard',
            loadComponent: () =>
              import('./features/admin/dashboard/dashboard').then((m) => m.Dashboard),
          },
          {
            path: 'parents/new',
            loadComponent: () =>
              import('./features/admin/register-parent/register-parent').then(
                (m) => m.RegisterParent,
              ),
          },
          {
            path: 'search',
            loadComponent: () =>
              import('./features/admin/find-parent/find-parent').then((m) => m.FindParent),
          },
          {
            path: 'payments/new',
            data: { title: 'Who is paying?' },
            loadComponent: () =>
              import('./features/admin/find-parent/find-parent').then((m) => m.FindParent),
          },
          {
            path: 'parents/:id/pay',
            loadComponent: () =>
              import('./features/admin/record-payment/record-payment').then((m) => m.RecordPayment),
          },
        ],
      },
    ],
  },

  { path: '**', redirectTo: '' },
];
