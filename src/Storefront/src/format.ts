const money = new Intl.NumberFormat('en', { style: 'currency', currency: 'SAR' });
const date = new Intl.DateTimeFormat('en', { dateStyle: 'medium', timeStyle: 'short' });

export const formatMoney = (amount: number) => money.format(amount);
export const formatDate = (value: string) => date.format(new Date(value));
export const orderNumber = (id: string) => id.slice(0, 8).toUpperCase();
