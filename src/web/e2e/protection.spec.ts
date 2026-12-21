import { expect, test } from '@playwright/test';

test('an administrator sets a route’s protection and bans an address', async ({ page }) => {
  await page.goto('/routes/new');
  await page.getByRole('textbox', { name: 'Hostname' }).fill('guarded.example.com');
  await page.getByRole('textbox', { name: 'Service or host' }).fill('guarded-web');
  await page.getByRole('spinbutton', { name: 'Port' }).fill('8080');
  await page.getByRole('button', { name: 'Create route' }).click();
  await page.getByRole('link', { name: 'guarded.example.com' }).click();

  await page.getByRole('combobox', { name: 'Level' }).selectOption('strict');
  await expect(page.getByRole('status').getByText('guarded.example.com is now Strict.')).toBeVisible();
  await page.locator('summary', { hasText: 'Single protections' }).click();
  await page.getByRole('combobox', { name: 'Setting for Block AI crawlers' }).selectOption('off');
  await expect(page.getByRole('combobox', { name: 'Setting for Block AI crawlers' })).toHaveValue('off');

  await page.goto('/protection');
  await expect(page.getByRole('cell', { name: 'guarded.example.com' })).toBeVisible();

  await page.goto('/bans');
  await page.getByRole('button', { name: 'Ban an address' }).click();
  await page.getByRole('textbox', { name: 'Address or network' }).fill('198.51.100.0/24');
  await page.getByRole('dialog').getByRole('button', { name: 'Ban address' }).click();
  await expect(page.getByRole('cell', { name: '198.51.100.0/24' })).toBeVisible();

  await page.getByRole('button', { name: 'Lift' }).click();
  await expect(page.getByText('No one is banned')).toBeVisible();
});
