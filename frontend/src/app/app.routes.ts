import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'claims', pathMatch: 'full' },
  {
    path: 'claims',
    loadComponent: () =>
      import('./features/claims/claim-list/claim-list.component').then(m => m.ClaimListComponent)
  },
  {
    path: 'claims/:id',
    loadComponent: () =>
      import('./features/claims/claim-detail/claim-detail.component').then(m => m.ClaimDetailComponent)
  }
];