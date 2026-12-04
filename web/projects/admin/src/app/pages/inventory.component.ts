import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiEnvelope, apiMessage } from '../core/models';

interface StockRow { productId: string; sku: string; name: string; quantity: number; }

@Component({
  selector: 'app-inventory',
  imports: [FormsModule],
  template: `
    <section class="page">
      <h1>Inventory</h1>
      <p class="muted">Adjustments are the opening-stock path until purchasing is added. A reason is required.</p>
      <table>
        <thead><tr><th>SKU</th><th>Product</th><th>On hand</th><th>Change</th><th>Reason</th><th></th></tr></thead>
        <tbody>
          @for (row of rows(); track row.productId) {
            <tr>
              <td>{{ row.sku }}</td>
              <td>{{ row.name }}</td>
              <td class="money">{{ row.quantity }}</td>
              <td><input type="number" [(ngModel)]="drafts[row.productId].delta" style="width:90px" /></td>
              <td><input [(ngModel)]="drafts[row.productId].reason" /></td>
              <td><button class="btn secondary" style="width:auto" (click)="adjust(row)">Save</button></td>
            </tr>
          }
        </tbody>
      </table>
      <p class="error">{{ error() }}</p>
    </section>
  `
})
export class InventoryComponent {
  private readonly http = inject(HttpClient);
  readonly rows = signal<StockRow[]>([]);
  readonly error = signal('');
  drafts: Record<string, { delta: number; reason: string }> = {};

  constructor() { this.load(); }

  load(): void {
    this.http.get<ApiEnvelope<StockRow[]>>('/api/v1/inventory').subscribe(response => {
      this.rows.set(response.data);
      for (const row of response.data) this.drafts[row.productId] ??= { delta: 0, reason: '' };
    });
  }

  adjust(row: StockRow): void {
    const draft = this.drafts[row.productId];
    this.http.post('/api/v1/inventory/adjustments', {
      productId: row.productId,
      quantityDelta: Number(draft.delta),
      reason: draft.reason
    }).subscribe({
      next: () => {
        draft.delta = 0;
        draft.reason = '';
        this.error.set('');
        this.load();
      },
      error: (err) => this.error.set(apiMessage(err))
    });
  }
}
