const euros = new Intl.NumberFormat('fr-FR', { style: 'currency', currency: 'EUR' })
const dateTime = new Intl.DateTimeFormat('fr-FR', { dateStyle: 'medium', timeStyle: 'short' })

export function formatPrice(amount: number): string {
  return euros.format(amount)
}

export function formatDateTime(isoDate: string): string {
  return dateTime.format(new Date(isoDate))
}
