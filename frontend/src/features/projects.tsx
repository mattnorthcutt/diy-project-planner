import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowUpRight, FolderKanban, Plus } from 'lucide-react'
import { Link } from 'react-router'
import { api } from '../api/client'
import { statuses, type Project, type ProjectDetail, type ProjectInput, type Status } from '../api/contracts'
import { DeleteButton, Editor, value } from '../components/editor'
import { Dialog, Empty, ErrorState, Loading } from '../components/ui'

export const projectListKey = ['planning', 'projects']
export const projectKey = (id: number) => ['planning', 'project', id]
export function StatusBadge({ status }: { status: Status }) {
  return <span className={'badge status-' + status}>{statuses[status]}</span>
}
export const date = (iso: string) => new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' }).format(new Date(iso))

export function ProjectEditor({ project, id, close, changed }: {
  project?: ProjectDetail; id?: number; close: () => void; changed: () => Promise<unknown>
}) {
  const detail = useQuery({
    queryKey: [...projectKey(id ?? 0), 'editor'],
    queryFn: ({ signal }) => api.get<ProjectDetail>('/projects/' + id, signal),
    enabled: !!id && !project,
    staleTime: 0,
  })
  if (!project && id && (detail.isPending || detail.error)) {
    return <Dialog title="Edit project" close={close}>
      {detail.error ? <ErrorState error={detail.error} retry={() => void detail.refetch()} /> : <Loading />}
    </Dialog>
  }
  const initial = project ?? detail.data
  return <Editor title={initial ? 'Edit project' : 'New project'} close={close} changed={changed}
    fields={<>
      <label>Project name<input name="name" required maxLength={200} defaultValue={initial?.name} /></label>
      <label>Category<input name="category" required maxLength={100} defaultValue={initial?.category} /></label>
      <label>Status<select name="status" defaultValue={initial?.status ?? 0}>{statuses.map((status, index) => <option key={status} value={index}>{status}</option>)}</select></label>
      <label>Description<textarea name="description" maxLength={4000} defaultValue={initial?.description ?? ''} rows={4} /></label>
    </>}
    save={form => {
      const input: ProjectInput = { name: value(form, 'name'), category: value(form, 'category'), description: value(form, 'description') || null, status: Number(value(form, 'status')) as Status }
      return api.write(initial ? 'PUT' : 'POST', '/projects' + (initial ? '/' + initial.id : ''), input)
    }}
  />
}

export function Projects({ dashboard = false }: { dashboard?: boolean }) {
  const query = useQueryClient()
  const [status, setStatus] = useState('')
  const [category, setCategory] = useState('')
  const [categoryInput, setCategoryInput] = useState('')
  const [editor, setEditor] = useState<number | 'new' | null>(null)
  const params = new URLSearchParams()
  if (status) params.set('status', status)
  if (category) params.set('category', category)
  const projects = useQuery({
    queryKey: [...projectListKey, status, category],
    queryFn: ({ signal }) => api.get<Project[]>('/projects?' + params, signal),
  })
  const changed = async () => {
    await Promise.all([query.invalidateQueries({ queryKey: projectListKey }), query.invalidateQueries({ queryKey: ['planning', 'project'] })])
  }
  return <>
    <header className="page-heading">
      <div><h1>{dashboard ? 'Dashboard' : 'Projects'}</h1><p>{dashboard ? 'Pick up where you left off on your DIY projects.' : 'Browse and manage your project plans.'}</p></div>
      <button className="button primary" onClick={() => setEditor('new')}><Plus size={18} /> New project</button>
    </header>
    <form className="filter surface" onSubmit={event => { event.preventDefault(); setCategory(categoryInput.trim()) }}>
      <label>Status<select value={status} onChange={event => setStatus(event.target.value)}>
        <option value="">All statuses</option>{statuses.map((item, index) => <option key={item} value={index}>{item}</option>)}
      </select></label>
      <label>Category<input value={categoryInput} maxLength={100} onChange={event => setCategoryInput(event.target.value)} placeholder="Exact category" /></label>
      <button className="button">Apply category</button>
      {(status || category) && <button type="button" className="button quiet" onClick={() => { setStatus(''); setCategory(''); setCategoryInput('') }}>Clear filters</button>}
    </form>
    {projects.isPending && <Loading />}
    {projects.error && <ErrorState error={projects.error} retry={() => void projects.refetch()} />}
    {projects.data?.length === 0 && <Empty title={status || category ? 'No matching projects' : 'Start your first project'}>
      {status || category ? 'Clear or change the filters to see other projects.' : 'Create a project to organize its steps, materials, and links.'}
    </Empty>}
    <div className="cards">
      {projects.data?.map(project => <article className="surface project-card" key={project.id}>
        <div className="row between"><span className="card-icon"><FolderKanban size={20} /></span><StatusBadge status={project.status} /></div>
        <div><h2><Link to={'/projects/' + project.id}>{project.name} <ArrowUpRight size={17} /></Link></h2><p>{project.category}</p></div>
        <footer className="row between"><small>Updated {date(project.updatedAt)}</small><div className="row">
          <button className="button quiet" onClick={() => setEditor(project.id)}>Edit</button>
          <DeleteButton name={project.name} remove={() => api.write('DELETE', '/projects/' + project.id)} changed={changed} />
        </div></footer>
      </article>)}
    </div>
    {editor !== null && <ProjectEditor key={editor} id={typeof editor === 'number' ? editor : undefined} close={() => setEditor(null)} changed={changed} />}
  </>
}
