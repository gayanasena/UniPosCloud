import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../core/auth.service';
import { ApiEnvelope, PageResult, ProductSummary, apiMessage, money } from '../core/models';

@Component({
  selector: 'app-products',
  imports: [FormsModule],
  template: `
    <section class="page split">
      <div>
        <h1>Products</h1>
        <input placeholder="Search name, SKU or barcode" [(ngModel)]="term" (keyup.enter)="load()" />
        <table>
          <thead><tr><th>SKU</th><th>Name</th><th>Price</th><th>On hand</th><th>Barcode</th><th></th></tr></thead>
          <tbody>
            @for (product of products(); track product.id) {
              <tr>
                <td>{{ product.sku }}</td>
                <td>{{ product.name }}</td>
                <td class="money">{{ money(product.sellingPrice, currency()) }}</td>
                <td>{{ product.trackStock ? product.onHand : '—' }}</td>
                <td>{{ product.barcodes[0] }}</td>
                <td>@if (auth.can('PRODUCT_EDIT')) { <button class="btn secondary" style="width:auto" (click)="archive(product)">Archive</button> }</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      @if (auth.can('PRODUCT_CREATE')) {
      <form class="card" (ngSubmit)="save()">
        <h2>Add product</h2>
        <label>Name <input name="name" [(ngModel)]="form.name" required /></label>
        <label>SKU <input name="sku" [(ngModel)]="form.sku" placeholder="Generated if empty" /></label>
        <label>Category <input name="category" [(ngModel)]="form.categoryName" /></label>
        <label>Selling price <input name="price" type="number" min="0" step="0.01" [(ngModel)]="form.sellingPrice" required /></label>
        <label>Cost <input name="cost" type="number" min="0" step="0.01" [(ngModel)]="form.costPrice" /></label>
        <label>Tax % <input name="tax" type="number" min="0" [(ngModel)]="form.taxRatePercent" /></label>
        <label><input name="inclusive" type="checkbox" [(ngModel)]="form.taxInclusive" /> Price includes tax</label>
        <label>Opening quantity <input name="opening" type="number" min="0" [(ngModel)]="form.openingQuantity" /></label>
        <label>Barcode <input name="barcode" [(ngModel)]="form.barcode" placeholder="Generated EAN-13 if empty" /></label>
        <p class="error">{{ error() }}</p>
        <button class="btn">Save product</button>
      </form>
      }
    </section>
  `
})
export class ProductsComponent {
  private readonly http = inject(HttpClient);
  readonly auth = inject(AuthService);
  readonly money = money;
  readonly products = signal<ProductSummary[]>([]);
  readonly error = signal('');
  term = '';
  form = this.empty();

  constructor() { this.load(); }

  currency(): string { return this.auth.user()?.currencyCode ?? 'LKR'; }

  load(): void {
    this.http.get<ApiEnvelope<PageResult<ProductSummary>>>('/api/v1/products', { params: { search: this.term, pageSize: 100 } })
      .subscribe(response => this.products.set(response.data.items));
  }

  save(): void {
    this.http.post<ApiEnvelope<ProductSummary>>('/api/v1/products', {
      ...this.form,
      sellingPrice: Number(this.form.sellingPrice),
      costPrice: Number(this.form.costPrice),
      taxRatePercent: Number(this.form.taxRatePercent),
      openingQuantity: Number(this.form.openingQuantity),
      trackStock: true
    }).subscribe({
      next: () => {
        this.form = this.empty();
        this.error.set('');
        this.load();
      },
      error: (err) => this.error.set(apiMessage(err))
    });
  }

  archive(product: ProductSummary): void {
    this.http.post(`/api/v1/products/${product.id}/archive`, {}).subscribe(() => this.load());
  }

  private empty() {
    return { name: '', sku: '', categoryName: '', sellingPrice: 0, costPrice: 0, taxRatePercent: 0, taxInclusive: false, openingQuantity: 0, barcode: '' };
  }
}
