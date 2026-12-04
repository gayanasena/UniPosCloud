import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ADMIN_APP, NAV, canSee, firstPath, usesAdmin } from '../core/access';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="shell">
      <aside class="nav">
        <div class="brand"><span class="mark">U</span><div><strong>Universal</strong><small>Cloud POS</small></div></div>
        @for (item of links(); track item.path) {
          <a [routerLink]="item.path" routerLinkActive="active">{{ item.label }}</a>
        }
        @if (showAdmin()) {
          <a class="nav-out" [href]="admin">Admin</a>
        }
      </aside>
      <section class="workspace">
        <header class="topbar">
          <strong class="shop-name">{{ auth.user()?.businessName }}</strong>
          <div class="userchip">
            <span class="avatar">{{ initials() }}</span>
            <span>{{ auth.user()?.fullName }}</span>
            <span class="role">{{ roleName() }}</span>
            <button class="btn secondary" (click)="signOut()">Sign out</button>
          </div>
        </header>
        <router-outlet />
      </section>
    </div>
  `
})
export class ShellComponent {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly admin = ADMIN_APP;
  readonly links = computed(() => {
    const permissions = this.auth.user()?.permissions ?? [];
    return NAV.filter(item => canSee(item, permissions));
  });
  readonly showAdmin = computed(() => usesAdmin(this.auth.user()?.permissions ?? [], this.auth.user()?.roles));

  constructor() {
    if (this.auth.refreshToken()) {
      this.auth.refresh().subscribe({ error: () => undefined });
    }
  }

  roleName(): string {
    return this.auth.user()?.roles?.[0] ?? 'Staff';
  }

  initials(): string {
    const parts = (this.auth.user()?.fullName ?? '').trim().split(/\s+/).slice(0, 2);
    return parts.map(part => part[0]?.toUpperCase() ?? '').join('') || 'U';
  }

  signOut(): void {
    this.auth.logout();
    void this.router.navigate(['/login']);
  }
}

@Component({
  selector: 'app-home-redirect',
  template: ''
})
export class HomeRedirect {
  constructor() {
    const auth = inject(AuthService);
    const router = inject(Router);
    void router.navigateByUrl(firstPath(auth.user()?.permissions ?? []));
  }
}
