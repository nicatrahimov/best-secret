import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { AdminLanguage } from '../admin-language';
import { OrderFormat } from './order-format';

describe('Order format', () => {
  it('shows Baku time, local money and grouped phone numbers', () => {
    let language = 'en';
    TestBed.configureTestingModule({
      providers: [{ provide: AdminLanguage, useValue: { active: () => language } }],
    });
    const format = TestBed.inject(OrderFormat);
    expect(format.date('2026-12-30T21:30:00Z')).toBe('31/12/2026, 01:30');
    expect(format.money(19.5, 'AZN')).toBe('19.5 AZN');
    expect(format.phone('+994501234567')).toBe('+994 50 123 45 67');
    expect(format.phone('+442079460958')).toBe('+442079460958');

    TestBed.resetTestingModule();
    language = 'az';
    TestBed.configureTestingModule({
      providers: [{ provide: AdminLanguage, useValue: { active: () => language } }],
    });
    expect(TestBed.inject(OrderFormat).date('2026-12-30T21:30:00Z')).toBe('31.12.2026, 01:30');
  });
});
