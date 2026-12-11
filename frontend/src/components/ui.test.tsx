// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { Empty, ErrorState } from './ui'

afterEach(cleanup)

it('announces failures and invokes retry', () => {
  const retry = vi.fn()
  render(<ErrorState error={new Error('Network unavailable')} retry={retry} />)
  expect(screen.getByRole('alert').textContent).toContain('Network unavailable')
  fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
  expect(retry).toHaveBeenCalledOnce()
})

it('provides a heading for empty views', () => {
  render(<Empty title="No projects">Create a project to begin.</Empty>)
  expect(screen.getByRole('heading', { name: 'No projects' })).toBeTruthy()
})
