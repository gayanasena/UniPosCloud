export const ADMIN_APP = 'http://localhost:4201';

export interface NavItem {
  path: string;
  label: string;
  any: string[];
}

export const NAV: NavItem[] = [
  { path: '/pos', label: 'Point of sale', any: ['SALE_CREATE'] },
  { path: '/sales', label: 'Sales', any: ['SALE_CREATE', 'SALE_REFUND'] },
  { path: '/shift', label: 'Register', any: ['SHIFT_MANAGE'] }
];

export function allows(permissions: string[] | undefined, codes: string[]): boolean {
  const held = permissions ?? [];
  return codes.some(code => held.includes(code));
}

export function canSee(item: NavItem, permissions: string[]): boolean {
  return allows(permissions, item.any);
}

export function firstPath(permissions: string[]): string {
  return NAV.find(item => canSee(item, permissions))?.path ?? '/login';
}

export function usesCounter(permissions: string[]): boolean {
  return allows(permissions, ['SALE_CREATE', 'SHIFT_MANAGE']);
}

export function usesAdmin(permissions: string[], roles?: string[]): boolean {
  const owner = (roles ?? []).some(role => role.toLowerCase() === 'owner');
  return owner || allows(permissions, ['PRODUCT_CREATE', 'PRODUCT_EDIT', 'STOCK_ADJUST', 'REPORT_FINANCIAL_VIEW']);
}
