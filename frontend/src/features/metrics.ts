import type { Progress } from '../api/contracts'

export function percent(progress: Progress) {
  return progress.total === 0 ? 0 : Math.round(100 * progress.completed / progress.total)
}
const amount = new Intl.NumberFormat(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
export const cost = (value: number) => amount.format(value)
export const difference = (actual: number, estimate: number) => (Math.round(actual * 100) - Math.round(estimate * 100)) / 100
