import { useEffect, useState } from 'react'
import { ClipboardList, FolderKanban, LayoutDashboard, LogOut, UserRound } from 'lucide-react'
import { Link, NavLink, Outlet } from 'react-router'
import { useLogout, useSession } from '../features/auth'
import { ToastContext } from './actions'
import { ErrorState } from './ui'

export function Layout() {
  const session = useSession()
  const logout = useLogout()
  const [toast, setToast] = useState('')
  useEffect(() => {
    if (!toast) return
    const timer = window.setTimeout(() => setToast(''), 5000)
    return () => window.clearTimeout(timer)
  }, [toast])
  return <ToastContext.Provider value={setToast}>
    <div className="app">
      <a className="skip" href="#main">Skip to content</a>
      <aside className="sidebar">
        <Link className="brand" to="/"><span className="brand-mark"><ClipboardList size={21} /></span>DIY Project Planner</Link>
        <nav aria-label="Main navigation">
          <NavLink to="/" end><LayoutDashboard size={18} /> Dashboard</NavLink>
          <NavLink to="/projects"><FolderKanban size={18} /> Projects</NavLink>
        </nav>
      </aside>
      <div className="app-body">
        <header className="topbar">
          <span>Workspace</span>
          <details className="account">
            <summary><UserRound size={17} /> {session.data?.userName}</summary>
            <div className="surface account-menu">
              <button className="button" onClick={() => logout.mutate()} disabled={logout.isPending}><LogOut size={17} /> Sign out</button>
              {logout.error && <ErrorState error={logout.error} />}
            </div>
          </details>
        </header>
        <main id="main" tabIndex={-1} className="page"><Outlet /></main>
      </div>
      {toast && <div className="toast surface" role="status">{toast}<button className="icon-button" onClick={() => setToast('')} aria-label="Dismiss notification">×</button></div>}
    </div>
  </ToastContext.Provider>
}
