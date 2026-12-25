import { Routes } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { AppShell } from './shared/shell/app-shell';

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
      { path: 'dashboard', loadComponent: () => import('./shared/shell/placeholder').then((m) => m.Placeholder), data: { title: 'Dashboard' } },
      {
        path: 'jobs',
        loadComponent: () => import('./features/jobs/pages/jobs-list-page').then((m) => m.JobsListPage)
      },
      {
        path: 'jobs/new',
        loadComponent: () => import('./features/jobs/pages/job-editor-page').then((m) => m.JobEditorPage)
      },
      {
        path: 'jobs/:id/edit',
        loadComponent: () => import('./features/jobs/pages/job-editor-page').then((m) => m.JobEditorPage)
      },
      {
        path: 'jobs/:id',
        loadComponent: () => import('./features/jobs/pages/job-detail-page').then((m) => m.JobDetailPage)
      },
      {
        path: 'day-view',
        loadComponent: () => import('./features/planning/pages/day-view-page').then((m) => m.DayViewPage)
      },
      {
        path: 'week-view',
        loadComponent: () => import('./features/planning/pages/week-view-page').then((m) => m.WeekViewPage)
      },
      { path: 'map', loadComponent: () => import('./shared/shell/placeholder').then((m) => m.Placeholder), data: { title: 'Live map' } },
      {
        path: 'staff',
        loadComponent: () => import('./features/admin/pages/staff-page').then((m) => m.StaffPage),
        canMatch: [roleGuard(['administrator'])],
      },
      {
        path: 'customers-sites',
        loadComponent: () => import('./features/customers-sites/pages/customers-sites-page').then((m) => m.CustomersSitesPage)
      },
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' }
    ]
  },
  {
    path: 'field',
    component: AppShell,
    canMatch: [authGuard, roleGuard(['field_staff'])],
    children: [
      { path: 'jobs', loadComponent: () => import('./shared/shell/placeholder').then((m) => m.Placeholder), data: { title: 'Today’s jobs' } },
      { path: '', redirectTo: 'jobs', pathMatch: 'full' }
    ]
  },
  { path: '', redirectTo: 'login', pathMatch: 'full' },
  { path: '**', redirectTo: 'login' }
];
