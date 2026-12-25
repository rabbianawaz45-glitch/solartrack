import { Routes } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { AppShell } from './shared/shell/app-shell';
import { Placeholder } from './shared/shell/placeholder';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./features/auth/pages/login/login').then((m) => m.Login)
  },
  {
    path: 'office',
    component: AppShell,
    canMatch: [authGuard, roleGuard(['planner', 'administrator'])],
    children: [
      { path: 'dashboard', component: Placeholder, data: { title: 'Dashboard' } },
      { path: 'day-view', component: Placeholder, data: { title: 'Day view' } },
      { path: 'week-view', component: Placeholder, data: { title: 'Week view' } },
      { path: 'map', component: Placeholder, data: { title: 'Live map' } },
      {
        path: 'staff',
        component: Placeholder,
        canMatch: [roleGuard(['administrator'])],
        data: { title: 'Staff' }
      },
      { path: 'customers-sites', component: Placeholder, data: { title: 'Customers and sites' } },
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' }
    ]
  },
  {
    path: 'field',
    component: AppShell,
    canMatch: [authGuard, roleGuard(['field_staff'])],
    children: [
      { path: 'jobs', component: Placeholder, data: { title: 'Today’s jobs' } },
      { path: '', redirectTo: 'jobs', pathMatch: 'full' }
    ]
  },
  { path: '', redirectTo: 'login', pathMatch: 'full' },
  { path: '**', redirectTo: 'login' }
];
