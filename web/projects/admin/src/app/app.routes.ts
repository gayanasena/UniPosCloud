import { Routes } from '@angular/router';
import { adminGuard, ownerGuard, permissionGuard } from './core/auth.guard';
import { DashboardComponent } from './pages/dashboard.component';
import { InventoryComponent } from './pages/inventory.component';
import { LoginComponent } from './pages/login.component';
import { ProductsComponent } from './pages/products.component';
import { ReportsComponent } from './pages/reports.component';
import { SalesComponent } from './pages/sales.component';
import { SettingsComponent } from './pages/settings.component';
import { HomeRedirect, ShellComponent } from './pages/shell.component';
import { ShiftComponent } from './pages/shift.component';
import { TeamComponent } from './pages/team.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  {
    path: '',
    component: ShellComponent,
    canActivate: [adminGuard],
    children: [
      { path: '', pathMatch: 'full', component: HomeRedirect },
      { path: 'dashboard', component: DashboardComponent, canActivate: [permissionGuard('REPORT_FINANCIAL_VIEW')] },
      { path: 'products', component: ProductsComponent, canActivate: [permissionGuard('PRODUCT_CREATE', 'PRODUCT_EDIT')] },
      { path: 'inventory', component: InventoryComponent, canActivate: [permissionGuard('STOCK_ADJUST')] },
      { path: 'sales', component: SalesComponent, canActivate: [permissionGuard('SALE_CREATE', 'SALE_REFUND', 'REPORT_FINANCIAL_VIEW')] },
      { path: 'reports', component: ReportsComponent, canActivate: [permissionGuard('REPORT_FINANCIAL_VIEW')] },
      { path: 'shift', component: ShiftComponent, canActivate: [permissionGuard('SHIFT_MANAGE')] },
      { path: 'settings', component: SettingsComponent, canActivate: [ownerGuard] },
      { path: 'team', component: TeamComponent, canActivate: [ownerGuard] }
    ]
  },
  { path: '**', redirectTo: '' }
];
