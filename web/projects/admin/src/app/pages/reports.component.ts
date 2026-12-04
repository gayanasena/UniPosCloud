import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiEnvelope, money } from '../core/models';

interface Report {
  from: string;
  to: string;
  currencyCode: string;
  saleCount: number;
  grossSales: number;
  discounts: number;
  tax: number;
  netSales: number;
  refunds: number;
  payments: { method: string; amount: number }[];
  products: { sku: string; name: string; quantity: number; total: number }[];
}

@Component({
  selector: 'app-reports',
  imports: [FormsModule],
  template: `
    <section class="page">
      <h1>Sales report</h1>
      <div class="row" style="max-width:480px">
        <label>From <input type="date" [(ngModel)]="from" /></label>
        <label>To <input type="date" [(ngModel)]="to" /></label>
      </div>
      <button class="btn" style="width:auto;margin-bottom:16px" (click)="load()">Run</button>
      @if (report(); as data) {
        <div class="stats">
          <article class="stat"><span>Bills</span><strong>{{ data.saleCount }}</strong></article>
          <article class="stat"><span>Net sales</span><strong>{{ money(data.netSales, data.currencyCode) }}</strong></article>
          <article class="stat"><span>Tax</span><strong>{{ money(data.tax, data.currencyCode) }}</strong></article>
          <article class="stat"><span>Refunds</span><strong>{{ money(data.refunds, data.currencyCode) }}</strong></article>
        </div>
        <h2>By product</h2>
        <table>
          <thead><tr><th>SKU</th><th>Product</th><th>Qty</th><th>Total</th></tr></thead>
          <tbody>
            @for (row of data.products; track row.sku) {
              <tr><td>{{ row.sku }}</td><td>{{ row.name }}</td><td>{{ row.quantity }}</td><td class="money">{{ money(row.total, data.currencyCode) }}</td></tr>
            }
          </tbody>
        </table>
      }
    </section>
  `
})
export class ReportsComponent {
  private readonly http = inject(HttpClient);
  readonly money = money;
  readonly report = signal<Report | null>(null);
  from = new Date().toISOString().slice(0, 10);
  to = this.from;

  constructor() { this.load(); }

  load(): void {
    this.http.get<ApiEnvelope<Report>>('/api/v1/reports/sales', { params: { from: this.from, to: this.to } })
      .subscribe(response => this.report.set(response.data));
  }
}
