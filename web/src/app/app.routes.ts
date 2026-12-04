import { Routes } from '@angular/router';
import { authGuard, permissionGuard } from './core/auth.guard';
import { LoginComponent } from './pages/login.component';
import { PosComponent } from './pages/pos.component';
import { RegisterComponent } from './pages/register.component';
import { SalesComponent } from './pages/sales.component';
import { HomeRedirect, ShellComponent } from './pages/shell.component';
import { ShiftComponent } from './pages/shift.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: 'register', component: RegisterComponent },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', component: HomeRedirect },
      { path: 'pos', component: PosComponent, canActivate: [permissionGuard('SALE_CREATE')] },
      { path: 'sales', component: SalesComponent, canActivate: [permissionGuard('SALE_CREATE', 'SALE_REFUND')] },
      { path: 'shift', component: ShiftComponent, canActivate: [permissionGuard('SHIFT_MANAGE')] }
    ]
  },
  { path: '**', redirectTo: '' }
];
