import { useEffect, useRef, type ReactNode } from 'react'
import { ClipboardList, LoaderCircle, X } from 'lucide-react'

export function Loading() {
  return <div className="skeleton surface" role="status"><LoaderCircle size={19} /> Loading…</div>
}

export function ErrorState({ error, retry }: { error: Error; retry?: () => void }) {
  return <div className="notice" role="alert">{error.message} {retry && <button className="button" onClick={retry}>Retry</button>}</div>
}

export function Empty({ title, children }: { title: string; children: ReactNode }) {
  return <div className="empty surface"><ClipboardList size={26} aria-hidden /><h2>{title}</h2><p>{children}</p></div>
}

export function Dialog({ title, close, busy = false, children }: {
  title: string; close: () => void; busy?: boolean; children: ReactNode
}) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const dialog = ref.current
    dialog?.showModal()
    return () => dialog?.close()
  }, [])
  return <dialog ref={ref} aria-label={title} onCancel={event => {
    event.preventDefault()
    if (!busy) close()
  }}>
    <header className="row between"><h2>{title}</h2><button type="button" className="icon-button" aria-label="Close" disabled={busy} onClick={close}><X size={20} /></button></header>
    {children}
  </dialog>
}
