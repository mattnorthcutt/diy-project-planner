export const statuses = ['Not started', 'In progress', 'On hold', 'Completed'] as const
export type Status = 0 | 1 | 2 | 3
export interface User { id: string; userName: string }
export interface Credentials { userName: string; password: string }
export interface ProjectInput { name: string; description: string | null; category: string; status: Status }
export interface Project extends Omit<ProjectInput, 'description'> {
  id: number
  createdAt: string
  updatedAt: string
}
export interface ProjectDetail extends Project { description: string | null }
export interface Progress { completed: number; total: number }
export interface Totals { estimatedTotal: number; actualTotal: number }
export interface Summary { project: ProjectDetail; stepProgress: Progress; materialTotals: Totals }
export interface StepInput { title: string; description: string | null; position: number }
export interface Step extends StepInput { id: number; projectId: number; isCompleted: boolean; createdAt: string }
export interface MaterialInput { name: string; quantity: number; estimatedCost: number; actualCost: number | null }
export interface Material extends MaterialInput { id: number; projectId: number; isPurchased: boolean }
export interface LinkInput { label: string; url: string }
export interface ResourceLink extends LinkInput { id: number; projectId: number | null; stepId: number | null }
