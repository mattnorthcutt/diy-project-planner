import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter, Link, Route, Routes } from 'react-router'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { ApiError } from './api/client'
import { Layout } from './components/layout'
import { Empty } from './components/ui'
import { AuthPage, RequireSession, SessionEvents } from './features/auth'
import { Projects } from './features/projects'
import { Workspace } from './features/workspace'
import './style.css'

const query = new QueryClient({
  defaultOptions: {
    queries: {
      retry: (count, error) => count < 1 && (!(error instanceof ApiError) || error.status === 0 || error.status >= 500),
    },
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode><QueryClientProvider client={query}><BrowserRouter>
    <SessionEvents />
    <Routes>
      <Route path="/login" element={<AuthPage key="login" />} />
      <Route path="/register" element={<AuthPage key="register" register />} />
      <Route element={<RequireSession />}><Route element={<Layout />}>
        <Route index element={<Projects key="dashboard" dashboard />} />
        <Route path="projects" element={<Projects key="projects" />} />
        <Route path="projects/:id/:section?" element={<Workspace />} />
        <Route path="*" element={<Empty title="Page unavailable"><Link to="/">Back to dashboard</Link></Empty>} />
      </Route></Route>
    </Routes>
  </BrowserRouter></QueryClientProvider></StrictMode>,
)
