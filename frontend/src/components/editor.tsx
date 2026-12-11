import { useContext, useState, type ReactNode, type FormEvent } from 'react'
import { useMutation } from '@tanstack/react-query'
import { ApiError } from '../api/client'
import { ToastContext } from './actions'
import { Dialog } from './ui'

export function Editor({ title, close, fields, save, changed, conflict }: {
  title: string
  close: () => void
  fields: ReactNode
  save: (data: FormData) => Promise<unknown>
  changed: () => Promise<unknown>
  conflict?: string
}) {
  const toast = useContext(ToastContext)
  const mutation = useMutation({
    mutationFn: save,
    onSuccess: async () => { await changed(); toast('Changes saved'); close() },
  })
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    mutation.mutate(new FormData(event.currentTarget))
  }
  const error = mutation.error
  return <Dialog title={title} close={close} busy={mutation.isPending}>
    <form onSubmit={submit}>
      <fieldset disabled={mutation.isPending}>{fields}</fieldset>
      {error && <div role="alert" className="notice">
        {error instanceof ApiError && error.problem?.errors
          ? <ul>{Object.values(error.problem.errors).flat().map((message, index) => <li key={index}>{message}</li>)}</ul>
          : error instanceof ApiError && error.status === 409 && conflict ? conflict : error.message}
      </div>}
      <footer className="row end">
        <button type="button" className="button" onClick={close} disabled={mutation.isPending}>Cancel</button>
        <button className="button primary" disabled={mutation.isPending}>{mutation.isPending ? 'Saving…' : 'Save'}</button>
      </footer>
    </form>
  </Dialog>
}

export function DeleteButton({ name, remove, changed }: {
  name: string; remove: () => Promise<unknown>; changed: () => Promise<unknown>
}) {
  const [open, setOpen] = useState(false)
  const toast = useContext(ToastContext)
  const deletion = useMutation({
    mutationFn: remove,
    onSuccess: async () => { await changed(); setOpen(false); toast('Item deleted') },
  })
  return <>
    <button className="button quiet danger" onClick={() => { deletion.reset(); setOpen(true) }}>Delete</button>
    {open && <Dialog title="Confirm deletion" close={() => setOpen(false)} busy={deletion.isPending}>
      <p>Delete “{name}”? This action is permanent.</p>
      {deletion.error && <p role="alert" className="notice">{deletion.error.message}</p>}
      <footer className="row end">
        <button className="button" autoFocus disabled={deletion.isPending} onClick={() => setOpen(false)}>Cancel</button>
        <button className="button danger-solid" disabled={deletion.isPending} onClick={() => deletion.mutate()}>{deletion.isPending ? 'Deleting…' : 'Delete'}</button>
      </footer>
    </Dialog>}
  </>
}

export const value = (form: FormData, name: string) => String(form.get(name) ?? '').trim()
