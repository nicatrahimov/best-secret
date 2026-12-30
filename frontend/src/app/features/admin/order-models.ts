export const orderStatuses = ['new', 'confirmed', 'delivered', 'cancelled'] as const;
export type OrderStatus = (typeof orderStatuses)[number];

export interface AdminOrderFilters {
  status: OrderStatus | '';
  search: string;
  page: number;
}

export interface AdminOrderRow {
  id: string;
  number: number;
  status: OrderStatus;
  phone: string | null;
  itemCount: number;
  total: number;
  currencyCode: string;
  createdAt: string;
  alertFailed: boolean;
}

export interface AdminOrderPage {
  items: AdminOrderRow[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface AdminOrderLine {
  brand: string;
  nameAz: string;
  nameEn: string;
  slugAz: string;
  slugEn: string;
  volume: string | null;
  colorAz: string | null;
  colorEn: string | null;
  colorCode: string | null;
  price: number;
  salePrice: number | null;
  discountPercent: number;
  quantity: number;
  lineTotal: number;
}

export interface AdminOrderDetails extends Omit<AdminOrderRow, 'itemCount'> {
  language: 'az' | 'en';
  subtotal: number;
  savings: number;
  statusChangedAt: string;
  telegramSentAt: string | null;
  lines: AdminOrderLine[];
}
