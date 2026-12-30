import { describe, expect, it } from 'vitest';
import { normalizePhone } from './phone';

describe('Phone number', () => {
  it.each([
    '0501234567',
    '501234567',
    '050 123 45 67',
    '(050) 123-45-67',
    '994501234567',
    '+994 50 123 45 67',
  ])('adds the Azerbaijani country code to %s', (value) =>
    expect(normalizePhone(value)).toBe('+994501234567'),
  );

  it('keeps an international number', () =>
    expect(normalizePhone('+44 20 7946 0958')).toBe('+442079460958'));

  it.each([
    '',
    '+',
    '123',
    '050123456',
    '05012345678',
    '+99450123456',
    '+9940501234567',
    '+0123456789',
    '+1234567890123456',
    '050 abc 45 67',
  ])('rejects "%s"', (value) => expect(normalizePhone(value)).toBeNull());
});
