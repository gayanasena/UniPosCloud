import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { AuthService } from '../core/auth.service';
import { REGISTER_APP } from '../core/access';
import { ApiEnvelope, money } from '../core/models';

interface Today {
  currencyCode: string;
  salesTotal: number;
  saleCount: number;
  refundTotal: number;
  productCount: number;
  lowStockCount: number;
}

@Component({
  selector: 'app-dashboard',
  imports: [],
  template: `
    <section class="page">
      <h1>Today</h1>
      <div class="stats">
        <article class="stat"><span>Sales</span><strong>{{ money(today()?.salesTotal ?? 0, today()?.currencyCode) }}</strong></article>
        <article class="stat"><span>Bills</span><strong>{{ today()?.saleCount ?? 0 }}</strong></article>
        <article class="stat"><span>Refunds</span><strong>{{ money(today()?.refundTotal ?? 0, today()?.currencyCode) }}</strong></article>
        <article class="stat"><span>At or below 5 on hand</span><strong>{{ today()?.lowStockCount ?? 0 }}</strong></article>
      </div>
      <p class="muted" style="margin-top:18px">{{ today()?.productCount ?? 0 }} stocked products. <a [href]="register">Open the register</a></p>
    </section>
  `
})
export class DashboardComponent {
  private readonly http = inject(HttpClient);
  readonly auth = inject(AuthService);
  readonly today = signal<Today | null>(null);
  readonly money = money;
  readonly register = REGISTER_APP;

  constructor() {
    this.http.get<ApiEnvelope<Today>>('/api/v1/dashboard/today').subscribe(response => this.today.set(response.data));
  }
}
