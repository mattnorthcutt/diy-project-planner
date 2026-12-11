import { useState } from 'react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { ExternalLink, Plus } from 'lucide-react'
import { api } from '../api/client'
import type { LinkInput, Material, MaterialInput, ResourceLink, Step, StepInput } from '../api/contracts'
import { DeleteButton, Editor, value } from '../components/editor'
import { Empty, ErrorState, Loading } from '../components/ui'
import { cost } from './metrics'

type Change = () => Promise<unknown>
type Resource = { id: number }
type CollectionProps<T> = {
  title: string
  singular: string
  path: string
  queryKey: (string | number)[]
  changed: Change
  name: (item: T) => string
  render: (item: T) => React.ReactNode
  fields: (item?: T, items?: T[]) => React.ReactNode
  payload: (form: FormData) => object
  conflict?: string
}
function Collection<T extends Resource>({ title, singular, path, queryKey, changed, name, render, fields, payload, conflict }: CollectionProps<T>) {
  const [editor, setEditor] = useState<T | 'new' | null>(null)
  const items = useQuery({ queryKey, queryFn: ({ signal }) => api.get<T[]>(path, signal) })
  const initial = editor && editor !== 'new' ? editor : undefined
  return <section className="collection">
    <header className="row between"><h2>{title}</h2><button className="button primary" onClick={() => setEditor('new')}><Plus size={17} /> Add {singular}</button></header>
    {items.isPending && <Loading />}
    {items.error && <ErrorState error={items.error} retry={() => void items.refetch()} />}
    {items.data?.length === 0 && <Empty title={'No ' + title.toLowerCase() + ' yet'}>Add a {singular} to get started.</Empty>}
    {items.data?.map(item => <article className="surface entry" key={item.id}>
      <div className="entry-content">{render(item)}</div>
      <div className="row">
        <button className="button quiet" onClick={() => setEditor(item)}>Edit</button>
        <DeleteButton name={name(item)} remove={() => api.write('DELETE', path + '/' + item.id)} changed={changed} />
      </div>
    </article>)}
    {editor && <Editor title={(initial ? 'Edit ' : 'Add ') + singular} close={() => setEditor(null)}
      changed={changed} conflict={conflict} fields={fields(initial, items.data)}
      save={form => api.write(initial ? 'PUT' : 'POST', path + (initial ? '/' + initial.id : ''), payload(form))} />}
  </section>
}

function Toggle({ path, field, checked, label, changed }: {
  path: string; field: string; checked: boolean; label: string; changed: Change
}) {
  const mutation = useMutation({ mutationFn: () => api.write('PATCH', path, { [field]: !checked }), onSuccess: changed })
  return <>
    <label className="check"><input type="checkbox" checked={checked} disabled={mutation.isPending} onChange={() => mutation.mutate()} /> {label}</label>
    {mutation.error && <ErrorState error={mutation.error} />}
  </>
}

export function Steps({ projectId, queryKey, changed }: { projectId: number; queryKey: (string | number)[]; changed: Change }) {
  const path = '/projects/' + projectId + '/steps'
  const [linksFor, setLinksFor] = useState<Step | null>(null)
  return <>
    <Collection<Step> title="Steps" singular="step" path={path} queryKey={queryKey} changed={changed} name={step => step.title}
      conflict="This position is occupied. Choose a position that is available."
      render={step => <>
        <div className="row"><span className="badge">{step.position}</span><h3>{step.title}</h3></div>
        {step.description && <p>{step.description}</p>}
        <div className="row">
          <Toggle path={path + '/' + step.id + '/completion'} field="isCompleted" checked={step.isCompleted} label="Completed" changed={changed} />
          <button className="button quiet" onClick={() => setLinksFor(step)}>Manage step links</button>
        </div>
      </>}
      fields={(step, items) => <>
        <label>Title<input name="title" required maxLength={200} defaultValue={step?.title} /></label>
        <label>Description<textarea name="description" maxLength={4000} defaultValue={step?.description ?? ''} rows={3} /></label>
        <label>Position<input name="position" type="number" required min={1} max={2147483647} step={1}
          defaultValue={step?.position ?? nextPosition(items ?? [])} /></label>
      </>}
      payload={(form): StepInput => ({ title: value(form, 'title'), description: value(form, 'description') || null, position: Number(value(form, 'position')) })}
    />
    {linksFor && <section className="step-links surface">
      <div className="row between"><h2>{linksFor.title}</h2><button className="button" onClick={() => setLinksFor(null)}>Close step links</button></div>
      <Links path={path + '/' + linksFor.id + '/resource-links'} queryKey={[...queryKey, 'links', linksFor.id]} changed={changed} />
    </section>}
  </>
}

function nextPosition(items: Step[]) {
  const max = items.at(-1)?.position ?? 0
  if (max < 2147483647) return max + 1
  let available = 1
  for (const item of items) {
    if (item.position !== available) break
    available++
  }
  return available
}

export function Materials({ projectId, queryKey, changed }: { projectId: number; queryKey: (string | number)[]; changed: Change }) {
  const path = '/projects/' + projectId + '/materials'
  return <Collection<Material> title="Materials" singular="material" path={path} queryKey={queryKey} changed={changed} name={item => item.name}
    render={item => <>
      <h3>{item.name}</h3>
      <dl className="line-meta">
        <div><dt>Quantity</dt><dd>{item.quantity}</dd></div>
        <div><dt>Estimated line cost</dt><dd>{cost(item.estimatedCost)}</dd></div>
        <div><dt>Actual line cost</dt><dd>{item.actualCost === null ? 'Unknown' : cost(item.actualCost)}</dd></div>
      </dl>
      <Toggle path={path + '/' + item.id + '/purchase'} field="isPurchased" checked={item.isPurchased} label="Purchased" changed={changed} />
    </>}
    fields={item => <>
      <label>Name<input name="name" required maxLength={200} defaultValue={item?.name} /></label>
      <label>Quantity<input name="quantity" required type="number" min="0.01" max="99999999.99" step="0.01" defaultValue={item?.quantity ?? 1} /></label>
      <label>Estimated line cost<input name="estimatedCost" required type="number" min="0" max="9999999999.99" step="0.01" defaultValue={item?.estimatedCost} /></label>
      <label>Actual line cost<input name="actualCost" type="number" min="0" max="9999999999.99" step="0.01" defaultValue={item?.actualCost ?? ''} /></label>
      <p className="muted">Enter the total for the whole line. Leave actual cost blank when it’s unknown.</p>
    </>}
    payload={(form): MaterialInput => ({
      name: value(form, 'name'), quantity: Number(value(form, 'quantity')), estimatedCost: Number(value(form, 'estimatedCost')),
      actualCost: value(form, 'actualCost') === '' ? null : Number(value(form, 'actualCost')),
    })}
  />
}

export function Links({ path, queryKey, changed }: { path: string; queryKey: (string | number)[]; changed: Change }) {
  return <Collection<ResourceLink> title="Resource links" singular="link" path={path} queryKey={queryKey} changed={changed} name={link => link.label}
    render={link => <>
      <h3>{/^https?:\/\//i.test(link.url)
        ? <a href={link.url} target="_blank" rel="noopener noreferrer">{link.label} <ExternalLink size={15} aria-label="Opens in a new tab" /></a>
        : link.label}</h3>
      <p className="break-url">{link.url}</p>
    </>}
    fields={link => <>
      <label>Label<input name="label" required maxLength={200} defaultValue={link?.label} /></label>
      <label>URL<input name="url" type="url" required maxLength={2048} pattern="https?://.+" title="Enter an absolute HTTP or HTTPS URL" defaultValue={link?.url} /></label>
    </>}
    payload={(form): LinkInput => ({ label: value(form, 'label'), url: value(form, 'url') })}
  />
}
