import { expect, test } from '@playwright/test';

test('an order with a phone number reaches the admin panel and changes status', async ({
  page,
  browser,
  baseURL,
}) => {
  const username = process.env.E2E_ADMIN_USERNAME;
  const password = process.env.E2E_ADMIN_PASSWORD;
  if (!username || !password) {
    throw new Error(
      'Set E2E_ADMIN_USERNAME and E2E_ADMIN_PASSWORD for the disposable Compose stack.',
    );
  }

  const shop = await browser.newPage({ baseURL, ignoreHTTPSErrors: true });
  await shop.goto('/mehsul/sidr-etri');
  await shop.getByRole('button', { name: 'Səbətə əlavə et', exact: true }).click();
  const cart = shop.getByRole('dialog', { name: 'Səbət' });
  await cart.getByLabel('Telefon nömrəsi (istəyə bağlı)').fill('055 765 43 21');
  await cart.getByRole('button', { name: 'Sifariş et', exact: true }).click();
  await expect(cart.getByRole('heading', { name: 'Sifarişiniz qəbul edildi' })).toBeFocused();
  await expect(cart).not.toContainText('765');
  const number = (await cart.locator('.order-number').innerText()).replace(/\D/g, '');
  await cart.getByRole('button', { name: 'Alış-verişə davam et' }).click();
  await shop.locator('.header-cart').click();
  await expect(cart.getByText('Səbətiniz boşdur')).toBeVisible();
  await shop.close();

  await page.goto('/admin/orders?search=' + number);
  await page.getByLabel('İstifadəçi adı', { exact: true }).fill(username);
  await page.getByLabel('Şifrə', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Daxil ol', exact: true }).click();
  await expect(page.getByRole('link', { name: /^Sifarişlər .*yeni sifariş/ })).toBeVisible();
  const row = page.locator('.admin-management-list li');
  await expect(row).toHaveCount(1);
  await expect(row).toContainText('+994 55 765 43 21');
  await expect(row).toContainText('80 AZN');
  await row.getByRole('link', { name: '№' + number }).click();

  await expect(page.getByRole('heading', { name: 'Sifariş №' + number })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Sidr ətri' })).toHaveAttribute(
    'href',
    '/mehsul/sidr-etri',
  );
  await expect(page.getByRole('link', { name: 'Zəng et' })).toHaveAttribute(
    'href',
    'tel:+994557654321',
  );
  const confirmed = page.getByRole('button', { name: 'Təsdiqləndi' });
  await confirmed.click();
  await expect(confirmed).toHaveAttribute('aria-pressed', 'true');
  await page.goBack();
  await expect(row).toContainText('Təsdiqləndi');
});
