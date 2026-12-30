/** Returns "+" and digits, or null when the text is not a phone number. The API applies the same rules. */
export function normalizePhone(value: string): string | null {
  const text = value.replace(/[\s().-]/g, '');
  const local = /^(?:\+?994|0)?([1-9]\d{8})$/.exec(text);
  if (local) return '+994' + local[1];
  return /^\+(?!994)[1-9]\d{7,14}$/.test(text) ? text : null;
}
