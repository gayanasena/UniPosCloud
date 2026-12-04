import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { NAV, REGISTER_APP, canSee, firstPath } from '../core/access';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="shell">
      <aside class="nav">
        <div class="brand"><span class="mark">A</span><div><strong>Admin</strong><small>Back office</small></div></div>
        @for (item of links(); track item.path) {
          <a [routerLink]="item.path" routerLinkActive="active">{{ item.label }}</a>
        }
        <a class="nav-out" [href]="register">Open register</a>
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
  readonly register = REGISTER_APP;
  private readonly router = inject(Router);
  readonly links = computed(() => {
    const user = this.auth.user();
    return NAV.filter(item => canSee(item, user?.permissions ?? [], user?.roles));
  });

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
    return parts.map(part => part[0]?.toUpperCase() ?? '').join('') || 'A';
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
    const user = auth.user();
    void router.navigateByUrl(firstPath(user?.permissions ?? [], user?.roles));
  }
}
