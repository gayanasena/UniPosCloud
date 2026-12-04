import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../core/auth.service';
import { ApiEnvelope, CurrentRegister, PageResult, ProductSummary, Receipt, apiMessage, money } from '../core/models';

interface CartLine {
  product: ProductSummary;
  quantity: number;
  discount: number;
}

@Component({
  selector: 'app-pos',
  imports: [FormsModule, DatePipe],
  template: `
    <section class="pos">
      <div class="pos-main">
        @if (!register()?.openSession) {
          <div class="shift-banner">
            <strong>The register is closed.</strong>
            @if (auth.can('SHIFT_MANAGE')) {
              <label>Opening cash
                <input type="number" min="0" [(ngModel)]="opening" />
              </label>
              <button class="btn" (click)="openShift()">Open shift</button>
            } @else {
              <span>An owner, sales, or finance user needs to open the register.</span>
            }
            <p class="error">{{ error() }}</p>
          </div>
        }
        <div class="search">
          <input class="scan-input" placeholder="Scan a barcode or search by name" [(ngModel)]="term" (keyup.enter)="onScanEnter()" />
        </div>
        <div class="product-grid">
          @for (product of products(); track product.id) {
            <button class="product-tile" (click)="add(product)">
              <strong>{{ product.name }}</strong>
              <span class="money">{{ money(product.sellingPrice, currency()) }}</span>
              <span class="muted">{{ product.onHand }} on hand</span>
            </button>
          }
        </div>
      </div>
      <aside class="cart">
        <div class="cart-head"><h2>Current bill</h2></div>
        <div class="cart-lines">
          @for (line of cart(); track line.product.id) {
            <div class="cart-line">
              <div>
                <strong>{{ line.product.name }}</strong>
                <div class="muted">{{ line.product.sku }}</div>
                <input type="number" min="1" [ngModel]="line.quantity" (ngModelChange)="setQty(line, $event)" style="width:80px" />
              </div>
              <div>
                <div class="money">{{ money(lineTotal(line), currency()) }}</div>
                <button class="btn secondary" (click)="remove(line)">Remove</button>
              </div>
            </div>
          } @empty {
            <p class="empty">Scan or tap a product. A keyboard scanner works without clicking the search box.</p>
          }
        </div>
        <div class="totals">
          <label>Customer <input [(ngModel)]="customerName" placeholder="Walk-in" /></label>
          @if (auth.can('DISCOUNT_APPLY')) {
            <label>Bill discount <input type="number" min="0" [(ngModel)]="invoiceDiscount" /></label>
          }
          <div><span>Total</span><strong class="money grand">{{ money(total(), currency()) }}</strong></div>
          <label>Cash received <input type="number" min="0" [(ngModel)]="cashReceived" /></label>
          <label>Bank transfer <input type="number" min="0" [(ngModel)]="bankAmount" /></label>
          <div><span>Change</span><strong class="money">{{ money(change(), currency()) }}</strong></div>
          <p class="error">{{ error() }}</p>
          <button class="btn good" [disabled]="busy() || !register()?.openSession" (click)="pay()">Take payment</button>
        </div>
      </aside>
    </section>
    @if (receipt(); as bill) {
      <div class="modal-back">
        <div class="modal-card">
          <article class="receipt">
            <strong>{{ bill.businessName }}</strong>
            <div>{{ bill.branchName }}</div>
            <div>{{ bill.invoiceNumber }}</div>
            <div>{{ bill.issuedAt | date:'short' }}</div>
            <hr />
            @for (line of bill.lines; track line.sku + line.name) {
              <div>{{ line.name }} × {{ line.quantity }} <span style="float:right">{{ money(line.lineTotal, bill.currencyCode) }}</span></div>
            }
            <hr />
            <div>Tax {{ money(bill.taxTotal, bill.currencyCode) }}</div>
            <div><strong>Total {{ money(bill.grandTotal, bill.currencyCode) }}</strong></div>
            <div>Tendered {{ money(bill.tendered, bill.currencyCode) }}</div>
            <div>Change {{ money(bill.changeDue, bill.currencyCode) }}</div>
            <p>Provisional layout. Sri Lanka VAT wording follows the operative IRD gazette before go-live.</p>
          </article>
          <div class="actions">
            <button class="btn" (click)="print()">Print</button>
            <button class="btn secondary" (click)="receipt.set(null)">New sale</button>
          </div>
        </div>
      </div>
    }
  `
})
export class PosComponent {
  private readonly http = inject(HttpClient);
  readonly auth = inject(AuthService);
  readonly money = money;
  readonly register = signal<CurrentRegister | null>(null);
  readonly products = signal<ProductSummary[]>([]);
  readonly cart = signal<CartLine[]>([]);
  readonly receipt = signal<Receipt | null>(null);
  readonly error = signal('');
  readonly busy = signal(false);
  term = '';
  customerName = '';
  invoiceDiscount = 0;
  opening = 0;
  cashReceived = 0;
  bankAmount = 0;
  private buffer = '';

  constructor() {
    this.loadRegister();
    this.search();
  }

  currency(): string {
    return this.auth.user()?.currencyCode ?? 'LKR';
  }

  @HostListener('window:keydown', ['$event'])
  onKey(event: KeyboardEvent): void {
    const target = event.target as HTMLElement | null;
    if (target && ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName)) return;
    if (event.key === 'Enter') {
      const code = this.buffer || this.term;
      this.buffer = '';
      if (code.trim()) this.scan(code.trim());
      return;
    }
    if (event.key.length === 1) this.buffer += event.key;
  }

  onScanEnter(): void {
    const value = this.term.trim();
    if (value.length >= 4 && !value.includes(' ')) this.scan(value);
    else this.search();
  }

  search(): void {
    this.http.get<ApiEnvelope<PageResult<ProductSummary>>>('/api/v1/products', { params: { search: this.term, pageSize: 24 } })
      .subscribe(response => this.products.set(response.data.items));
  }

  scan(code: string): void {
    this.http.get<ApiEnvelope<ProductSummary>>('/api/v1/barcodes/lookup', { params: { code } }).subscribe({
      next: response => {
        this.add(response.data);
        this.term = '';
        this.error.set('');
      },
      error: () => {
        this.term = code;
        this.search();
        this.error.set('No product for that barcode. Showing search matches.');
      }
    });
  }

  add(product: ProductSummary): void {
    this.cart.update(lines => {
      const existing = lines.find(line => line.product.id === product.id);
      if (existing) return lines.map(line => line.product.id === product.id ? { ...line, quantity: line.quantity + 1 } : line);
      return [...lines, { product, quantity: 1, discount: 0 }];
    });
    this.cashReceived = this.total();
  }

  setQty(line: CartLine, quantity: number): void {
    this.cart.update(lines => lines.map(item => item === line ? { ...item, quantity: Number(quantity) || 1 } : item));
    this.cashReceived = this.total();
  }

  remove(line: CartLine): void {
    this.cart.update(lines => lines.filter(item => item !== line));
    this.cashReceived = this.total();
  }

  lineTotal(line: CartLine): number {
    const gross = line.quantity * line.product.sellingPrice - line.discount;
    if (line.product.taxInclusive || line.product.taxRatePercent === 0) return gross;
    return gross + gross * line.product.taxRatePercent / 100;
  }

  total(): number {
    return Math.max(0, this.cart().reduce((sum, line) => sum + this.lineTotal(line), 0) - Number(this.invoiceDiscount || 0));
  }

  change(): number {
    return Math.max(0, Number(this.cashReceived || 0) - Math.max(0, this.total() - Number(this.bankAmount || 0)));
  }

  openShift(): void {
    this.http.post<ApiEnvelope<unknown>>('/api/v1/shifts/open', { openingAmount: Number(this.opening) || 0 }).subscribe({
      next: () => this.loadRegister(),
      error: (err) => this.error.set(apiMessage(err))
    });
  }

  pay(): void {
    const total = round2(this.total());
    const bank = round2(Number(this.bankAmount) || 0);
    const cashApplied = round2(total - bank);
    const tendered = round2(Number(this.cashReceived) || 0);
    if (this.cart().length === 0) return;
    if (bank < 0 || cashApplied < 0 || tendered < cashApplied) {
      this.error.set('Cash received does not cover the cash portion.');
      return;
    }
    const payments = [];
    if (cashApplied > 0 || total === 0) payments.push({ method: 'Cash', amount: 0, tendered });
    if (bank > 0) payments.push({ method: 'BankTransfer', amount: bank, tendered: bank });
    this.busy.set(true);
    this.error.set('');
    this.http.post<ApiEnvelope<Receipt>>('/api/v1/sales/checkout', {
      idempotencyKey: crypto.randomUUID(),
      customerName: this.customerName || null,
      invoiceDiscount: this.auth.can('DISCOUNT_APPLY') ? Number(this.invoiceDiscount) || 0 : 0,
      lines: this.cart().map(line => ({ productId: line.product.id, quantity: line.quantity, lineDiscount: line.discount })),
      payments
    }).subscribe({
      next: response => {
        this.receipt.set(response.data);
        this.cart.set([]);
        this.customerName = '';
        this.invoiceDiscount = 0;
        this.bankAmount = 0;
        this.cashReceived = 0;
        this.busy.set(false);
        this.search();
      },
      error: (err) => {
        this.error.set(apiMessage(err));
        this.busy.set(false);
      }
    });
  }

  print(): void {
    window.print();
  }

  private loadRegister(): void {
    this.http.get<ApiEnvelope<CurrentRegister>>('/api/v1/registers/current').subscribe(response => this.register.set(response.data));
  }
}

function round2(value: number): number {
  return Math.round((value + Number.EPSILON) * 100) / 100;
}
