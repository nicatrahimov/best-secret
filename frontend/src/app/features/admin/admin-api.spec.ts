import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AdminApi } from './admin-api';

describe('Admin API', () => {
  let api: AdminApi;
  let http: HttpTestingController;
  const identity = { id: 'admin-id', username: 'admin' };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    api = TestBed.inject(AdminApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('uses the cookie session check to establish identity and clears identity after logout', () => {
    api.login('admin', 'sample-password').subscribe();
    const login = http.expectOne({ method: 'POST', url: '/api/v1/admin/auth/login' });
    expect(login.request.body).toEqual({ username: 'admin', password: 'sample-password' });
    expect(login.request.transferCache).toBe(false);
    login.flush(identity);
    expect(api.identity()).toBeNull();

    api.checkSession().subscribe();
    http.expectOne('/api/v1/admin/auth/me').flush(identity);
    expect(api.identity()).toEqual(identity);

    api.logout().subscribe();
    http.expectOne({ method: 'POST', url: '/api/v1/admin/auth/logout' }).flush(null);
    expect(api.identity()).toBeNull();
  });

  it('redirects to sign-in on an expired session without treating a service error as logout', () => {
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    api.checkSession().subscribe();
    http.expectOne('/api/v1/admin/auth/me').flush(identity);

    api.dashboard().subscribe({ error: () => undefined });
    http.expectOne('/api/v1/admin/dashboard').flush(null, {
      status: 503,
      statusText: 'Unavailable',
    });
    expect(api.identity()).toEqual(identity);
    expect(navigate).not.toHaveBeenCalled();

    api.dashboard().subscribe({ error: () => undefined });
    http.expectOne('/api/v1/admin/dashboard').flush(null, {
      status: 401,
      statusText: 'Unauthorized',
    });
    expect(api.identity()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/admin/login'], {
      queryParams: { returnUrl: '/', expired: '1' },
      replaceUrl: true,
    });
  });

  it('uses the admin filter names and patches the selected flag alone', () => {
    api
      .products({
        q: 'Dior',
        status: 'needsAttention',
        categoryId: 'category',
        audience: 'men',
        page: 2,
      })
      .subscribe();
    const request = http.expectOne((request) => request.url === '/api/v1/admin/products');
    expect(request.request.params.get('status')).toBe('needsAttention');
    expect(request.request.params.get('audience')).toBe('men');
    expect(request.request.params.get('categoryId')).toBe('category');
    expect(request.request.params.get('q')).toBe('Dior');
    expect(request.request.params.get('page')).toBe('2');
    request.flush({ items: [], totalCount: 0, page: 2, pageSize: 20 });

    api.setProductFlag('product-id', 'isFeatured', false).subscribe();
    const change = http.expectOne({
      method: 'PATCH',
      url: '/api/v1/admin/products/product-id/flags',
    });
    expect(change.request.body).toEqual({ isFeatured: false });
    change.flush(null);
  });

  it('manages BirMarket stores and starts and reads background sync status', () => {
    const store = {
      id: 'store-id',
      name: 'TREND',
      catalogUrl: 'https://birmarket.az/merchant/16289-trend',
      isEnabled: true,
      priority: 2,
    };
    api.birMarketStores().subscribe();
    http.expectOne({ method: 'GET', url: '/api/v1/admin/birmarket/stores' }).flush([store]);
    api.addBirMarketStore(store.name, store.catalogUrl).subscribe();
    const add = http.expectOne({ method: 'POST', url: '/api/v1/admin/birmarket/stores' });
    expect(add.request.body).toEqual({ name: store.name, catalogUrl: store.catalogUrl });
    add.flush(store);
    api.setBirMarketStoreEnabled(store.id, false).subscribe();
    const toggle = http.expectOne({
      method: 'PATCH',
      url: '/api/v1/admin/birmarket/stores/store-id',
    });
    expect(toggle.request.body).toEqual({ isEnabled: false });
    toggle.flush(null);
    api.setBirMarketStorePriority(store.id, 1).subscribe();
    const priority = http.expectOne({
      method: 'PATCH',
      url: '/api/v1/admin/birmarket/stores/store-id/priority',
    });
    expect(priority.request.body).toEqual({ priority: 1 });
    priority.flush(null);
    const status = {
      id: 'job-id',
      state: 'queued',
      startedAt: null,
      finishedAt: null,
      result: null,
      error: null,
    };
    api.startBirMarketSync().subscribe();
    http.expectOne({ method: 'POST', url: '/api/v1/admin/birmarket/sync' }).flush(status);
    api.birMarketSyncStatus().subscribe();
    http.expectOne({ method: 'GET', url: '/api/v1/admin/birmarket/sync' }).flush(status);
    api.birMarketFailures().subscribe();
    http.expectOne({ method: 'GET', url: '/api/v1/admin/birmarket/failures' }).flush([]);
    api.retryBirMarketFailures().subscribe();
    http
      .expectOne({ method: 'POST', url: '/api/v1/admin/birmarket/retry' })
      .flush({ ...status, retryOnly: true });
  });

  it('sends the complete sibling order and the single-image multipart field', () => {
    api.reorderCategories('parent', ['second', 'first']).subscribe();
    const reorder = http.expectOne({ method: 'PUT', url: '/api/v1/admin/categories/order' });
    expect(reorder.request.body).toEqual({ parentId: 'parent', orderedIds: ['second', 'first'] });
    reorder.flush(null);

    const file = new File(['contents'], 'banner.webp', { type: 'image/webp' });
    api.setManagedImage('banners', 'banner-id', file).subscribe();
    const upload = http.expectOne({ method: 'POST', url: '/api/v1/admin/banners/banner-id/image' });
    const body = upload.request.body as FormData;
    expect(body.getAll('file')).toEqual([file]);
    expect(body.has('files')).toBe(false);
    expect(upload.request.headers.has('Content-Type')).toBe(false);
    upload.flush({ imageKey: 'banners/banner-id/image-id' });
  });

  it('loads persisted BirMarket warnings', () => {
    const warning = {
      id: 'warning-id',
      jobId: 'job-id',
      severity: 'warning',
      message: 'Image download failed',
      occurredAt: '2026-12-29T12:00:00Z',
    };
    api.birMarketWarnings().subscribe((warnings) => expect(warnings).toEqual([warning]));
    http.expectOne('/api/v1/admin/birmarket/warnings').flush([warning]);
  });

  it('loads and marks notifications and applies a bulk edit', () => {
    api.notifications().subscribe();
    http.expectOne({ method: 'GET', url: '/api/v1/admin/notifications' }).flush([]);
    api.markNotificationsRead(['notice']).subscribe();
    const mark = http.expectOne({ method: 'PATCH', url: '/api/v1/admin/notifications/read' });
    expect(mark.request.body).toEqual(['notice']);
    mark.flush(null);
    const change = {
      productIds: ['first', 'second'],
      isActive: true,
      categoryId: 'category',
      audienceId: null,
      replaceCategories: false,
      replaceAudiences: false,
    };
    api.bulkEditProducts(change).subscribe((result) => expect(result.updated).toBe(2));
    const bulk = http.expectOne({ method: 'PATCH', url: '/api/v1/admin/products/bulk' });
    expect(bulk.request.body).toEqual(change);
    bulk.flush({ updated: 2 });
  });

  it('uses distinct requests for the current password change and an admin reset', () => {
    api.changeOwnPassword('current-password', 'new-password').subscribe();
    const own = http.expectOne({ method: 'PUT', url: '/api/v1/admin/auth/password' });
    expect(own.request.body).toEqual({
      currentPassword: 'current-password',
      newPassword: 'new-password',
    });
    own.flush(null);

    api.setUserPassword('other-admin', 'reset-password').subscribe();
    const reset = http.expectOne({
      method: 'PUT',
      url: '/api/v1/admin/users/other-admin/password',
    });
    expect(reset.request.body).toEqual({ password: 'reset-password' });
    reset.flush(null);
  });
});
