import { useEffect, useRef } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ClipboardList, ArrowRight } from 'lucide-react'
import { Link, Navigate, Outlet, useLocation, useNavigate } from 'react-router'
import { z } from 'zod'
import { api, ApiError, onSessionExpired, refreshCsrf, resetCsrf } from '../api/client'
import type { Credentials, User } from '../api/contracts'
import { ErrorState, Loading } from '../components/ui'

const sessionKey = ['session']
export function useSession() {
  return useQuery({
    queryKey: sessionKey,
    queryFn: async ({ signal }) => {
      try { return await api.get<User>('/auth/me', signal, false) }
      catch (error) { if (error instanceof ApiError && error.status === 401) return null; throw error }
    },
    staleTime: 60_000,
  })
}

export function SessionEvents() {
  const query = useQueryClient()
  const session = useSession()
  const previousUser = useRef<string | undefined>(undefined)
  const userId = session.data?.id
  useEffect(() => {
    if (previousUser.current && previousUser.current !== userId) {
      query.removeQueries({ queryKey: ['planning'] })
      void refreshCsrf().catch(() => {})
    }
    previousUser.current = userId
  }, [query, userId])
  useEffect(() => onSessionExpired(() => {
    resetCsrf()
    void query.cancelQueries({ queryKey: sessionKey })
    query.setQueryData(sessionKey, null)
    query.removeQueries({ queryKey: ['planning'] })
    void refreshCsrf().catch(() => {})
  }), [query])
  return null
}

export function RequireSession() {
  const session = useSession()
  const location = useLocation()
  if (session.isPending) return <main className="center"><Loading /></main>
  if (session.error) return <main className="center"><ErrorState error={session.error} retry={() => void session.refetch()} /></main>
  return session.data ? <Outlet /> : <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
}

export function useLogout() {
  const query = useQueryClient()
  return useMutation({
    mutationFn: () => api.write('POST', '/auth/logout'),
    onSuccess: async () => {
      await query.cancelQueries({ queryKey: sessionKey })
      query.setQueryData(sessionKey, null)
      query.removeQueries({ queryKey: ['planning'] })
      await refreshCsrf().catch(() => {})
    },
  })
}

export function AuthPage({ register = false }: { register?: boolean }) {
  const query = useQueryClient()
  const session = useSession()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: string } | null)?.from
  const destination = from?.startsWith('/') && !from.startsWith('//') ? from : '/'
  const schema = z.object({
    userName: z.string().min(3, 'Use at least 3 characters.').max(64).regex(/^[A-Za-z0-9_.-]+$/, 'Use letters, numbers, periods, underscores, or hyphens.'),
    password: z.string().min(register ? 15 : 1, register ? 'Use at least 15 characters.' : 'Enter your password.').max(128),
  })
  const { register: field, handleSubmit, formState: { errors } } = useForm<Credentials>({ resolver: zodResolver(schema) })
  const mutation = useMutation({
    mutationFn: (values: Credentials) => api.write('POST', register ? '/auth/register' : '/auth/login', values, false),
    onSuccess: async () => {
      if (register) {
        navigate('/login', { replace: true, state: { created: true, from } })
        return
      }
      await refreshCsrf().catch(() => {})
      await query.invalidateQueries({ queryKey: sessionKey })
    },
  })
  if (session.isPending) return <main className="center"><Loading /></main>
  if (session.data) return <Navigate to={destination} replace />
  const created = (location.state as { created?: boolean } | null)?.created
  return <main className="auth-page">
    <section className="auth-intro">
      <Link to="/login" className="brand"><span className="brand-mark"><ClipboardList size={21} /></span> DIY Project Planner</Link>
      <div><h1>Make a plan.<br />Build it.</h1><p>Keep your project steps, shopping list, and reference links together.</p></div>
    </section>
    <section className="auth-panel surface">
      <h2>{register ? 'Create your account' : 'Sign in'}</h2>
      <p>{register ? 'Choose a handle and a password to get started.' : 'Open your project workspace.'}</p>
      {created && !register && <p role="status" className="success">Account created. Sign in to continue.</p>}
      {session.error && <ErrorState error={session.error} retry={() => void session.refetch()} />}
      <form onSubmit={handleSubmit(values => mutation.mutate(values))} noValidate>
        <label>Handle<input {...field('userName')} autoComplete="username" aria-invalid={!!errors.userName} aria-describedby={errors.userName ? 'handle-error' : undefined} /></label>
        {errors.userName && <small role="alert" id="handle-error">{errors.userName.message}</small>}
        <label>Password<input {...field('password')} type="password" autoComplete={register ? 'new-password' : 'current-password'} aria-invalid={!!errors.password} aria-describedby={errors.password ? 'password-error' : undefined} /></label>
        {errors.password && <small role="alert" id="password-error">{errors.password.message}</small>}
        {mutation.error && <div className="notice" role="alert">{mutation.error instanceof ApiError && mutation.error.status === (register ? 409 : 401)
          ? register ? 'That handle is unavailable.' : 'Sign-in failed. Check your handle and password.'
          : mutation.error.message}</div>}
        <button className="button primary" disabled={mutation.isPending}>{mutation.isPending ? 'Please wait…' : register ? 'Create account' : 'Sign in'} <ArrowRight size={17} /></button>
      </form>
      <p>{register ? 'Already have an account?' : 'New here?'} <Link to={register ? '/login' : '/register'} state={{ from }}>{register ? 'Sign in' : 'Create an account'}</Link></p>
    </section>
  </main>
}
