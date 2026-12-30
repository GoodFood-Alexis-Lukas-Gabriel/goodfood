const euros = new Intl.NumberFormat('fr-FR', { style: 'currency', currency: 'EUR' })
const dateTime = new Intl.DateTimeFormat('fr-FR', { dateStyle: 'medium', timeStyle: 'short' })
const time = new Intl.DateTimeFormat('fr-FR', { timeStyle: 'short' })

export function formatPrice(amount: number): string {
  return euros.format(amount)
}

/** « 1 article », « 3 articles ». */
export function formatItemCount(count: number): string {
  return `${count} article${count > 1 ? 's' : ''}`
}

export function formatDateTime(isoDate: string): string {
  return dateTime.format(new Date(isoDate))
}

export function formatTime(isoDate: string): string {
  return time.format(new Date(isoDate))
}
