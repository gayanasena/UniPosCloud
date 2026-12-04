import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../core/auth.service';
import { ApiEnvelope, PageResult, apiMessage, money } from '../core/models';

interface SaleSummary { id: string; invoiceNumber: string; issuedAt: string; customerName?: string; grandTotal: number; refundedAmount: number; currencyCode: string; }
interface Returnable { saleLineId: string; name: string; remainingQuantity: number; }
interface SaleDetail { receipt: { invoiceNumber: string }; returnableLines: Returnable[]; }

@Component({
  selector: 'app-sales',
  imports: [FormsModule, DatePipe],
  template: `
    <section class="page">
      <h1>Sales</h1>
      <table>
        <thead><tr><th>Invoice</th><th>When</th><th>Customer</th><th>Total</th><th>Refunded</th><th></th></tr></thead>
        <tbody>
          @for (sale of sales(); track sale.id) {
            <tr>
              <td>{{ sale.invoiceNumber }}</td>
              <td>{{ sale.issuedAt | date:'short' }}</td>
              <td>{{ sale.customerName || 'Walk-in' }}</td>
              <td class="money">{{ money(sale.grandTotal, sale.currencyCode) }}</td>
              <td class="money">{{ money(sale.refundedAmount, sale.currencyCode) }}</td>
              <td>@if (auth.can('SALE_REFUND')) { <button class="btn secondary" style="width:auto" (click)="open(sale)">Return</button> }</td>
            </tr>
          }
        </tbody>
      </table>
      @if (detail(); as current) {
        <form class="card" style="margin-top:16px" (ngSubmit)="submit()">
          <h2>Return {{ current.receipt.invoiceNumber }}</h2>
          @for (line of current.returnableLines; track line.saleLineId) {
            <label>{{ line.name }} · remaining {{ line.remainingQuantity }}
              <input type="number" min="0" [max]="line.remainingQuantity" [(ngModel)]="quantities[line.saleLineId]" [name]="line.saleLineId" />
            </label>
          }
          <label>Reason <input name="reason" [(ngModel)]="reason" required /></label>
          <label>Stock
            <select name="disposition" [(ngModel)]="disposition">
              <option value="Sellable">Return to sellable stock</option>
              <option value="Damaged">Damaged, do not restock</option>
            </select>
          </label>
          <p class="error">{{ error() }}</p>
          <button class="btn">Refund cash</button>
        </form>
      }
    </section>
  `
})
export class SalesComponent {
  private readonly http = inject(HttpClient);
  readonly auth = inject(AuthService);
  readonly money = money;
  readonly sales = signal<SaleSummary[]>([]);
  readonly detail = signal<SaleDetail | null>(null);
  readonly error = signal('');
  quantities: Record<string, number> = {};
  reason = '';
  disposition = 'Sellable';
  private saleId = '';

  constructor() {
    this.http.get<ApiEnvelope<PageResult<SaleSummary>>>('/api/v1/sales').subscribe(response => this.sales.set(response.data.items));
  }

  open(sale: SaleSummary): void {
    this.saleId = sale.id;
    this.http.get<ApiEnvelope<SaleDetail>>(`/api/v1/sales/${sale.id}`).subscribe(response => {
      this.detail.set(response.data);
      this.quantities = {};
      for (const line of response.data.returnableLines) this.quantities[line.saleLineId] = 0;
    });
  }

  submit(): void {
    const lines = Object.entries(this.quantities)
      .filter(([, quantity]) => Number(quantity) > 0)
      .map(([saleLineId, quantity]) => ({ saleLineId, quantity: Number(quantity), disposition: this.disposition }));
    this.http.post(`/api/v1/sales/${this.saleId}/returns`, {
      idempotencyKey: crypto.randomUUID(),
      reason: this.reason,
      refundMethod: 'Cash',
      lines
    }).subscribe({
      next: () => {
        this.detail.set(null);
        this.reason = '';
        this.error.set('');
        this.http.get<ApiEnvelope<PageResult<SaleSummary>>>('/api/v1/sales').subscribe(response => this.sales.set(response.data.items));
      },
      error: (err) => this.error.set(apiMessage(err))
    });
  }
}
