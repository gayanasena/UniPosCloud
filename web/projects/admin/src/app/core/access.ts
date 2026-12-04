export const REGISTER_APP = 'http://localhost:4200';

export interface NavItem {
  path: string;
  label: string;
  any: string[];
  ownerOnly?: boolean;
}

export const NAV: NavItem[] = [
  { path: '/dashboard', label: 'Home', any: ['REPORT_FINANCIAL_VIEW'] },
  { path: '/products', label: 'Products', any: ['PRODUCT_CREATE', 'PRODUCT_EDIT'] },
  { path: '/inventory', label: 'Inventory', any: ['STOCK_ADJUST'] },
  { path: '/sales', label: 'Sales', any: ['SALE_CREATE', 'SALE_REFUND', 'REPORT_FINANCIAL_VIEW'] },
  { path: '/reports', label: 'Reports', any: ['REPORT_FINANCIAL_VIEW'] },
  { path: '/shift', label: 'Register', any: ['SHIFT_MANAGE'] },
  { path: '/settings', label: 'Business', any: ['BUSINESS_SETTINGS_MANAGE'], ownerOnly: true },
  { path: '/team', label: 'Team', any: ['USER_MANAGE'], ownerOnly: true }
];

export function isOwner(roles: string[] | undefined): boolean {
  return (roles ?? []).some(role => role.toLowerCase() === 'owner');
}

export function allows(permissions: string[] | undefined, codes: string[]): boolean {
  const held = permissions ?? [];
  return codes.some(code => held.includes(code));
}

export function canSee(item: NavItem, permissions: string[], roles: string[] | undefined): boolean {
  if (item.ownerOnly && !isOwner(roles)) return false;
  return allows(permissions, item.any);
}

export function firstPath(permissions: string[], roles?: string[]): string {
  return NAV.find(item => canSee(item, permissions, roles))?.path ?? '/login';
}

export function usesAdmin(permissions: string[], roles?: string[]): boolean {
  return isOwner(roles) || allows(permissions, [
    'PRODUCT_CREATE',
    'PRODUCT_EDIT',
    'STOCK_ADJUST',
    'REPORT_FINANCIAL_VIEW',
    'BUSINESS_SETTINGS_MANAGE',
    'USER_MANAGE'
  ]);
}
