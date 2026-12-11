import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft } from 'lucide-react'
import { Link, NavLink, useParams } from 'react-router'
import { api } from '../api/client'
import type { Summary } from '../api/contracts'
import { Empty, ErrorState, Loading } from '../components/ui'
import { Links, Materials, Steps } from './collections'
import { cost, difference, percent } from './metrics'
import { date, ProjectEditor, projectKey, projectListKey, StatusBadge } from './projects'

export function Workspace() {
  const params = useParams()
  const id = Number(params.id)
  const valid = Number.isInteger(id) && id > 0 && id <= 2147483647
  const section = params.section ?? 'overview'
  const [editing, setEditing] = useState(false)
  const query = useQueryClient()
  const key = projectKey(id)
  const path = '/projects/' + id
  const summary = useQuery({ queryKey: [...key, 'summary'], queryFn: ({ signal }) => api.get<Summary>(path + '/summary', signal), enabled: valid })
  const changed = () => query.invalidateQueries({ queryKey: key })
  if (!valid) return <Empty title="Project unavailable"><Link to="/projects">Go to projects</Link></Empty>
  if (summary.isPending) return <Loading />
  if (summary.error) return <><Link to="/projects">All projects</Link><ErrorState error={summary.error} retry={() => void summary.refetch()} /></>
  const { project, stepProgress, materialTotals } = summary.data
  const progress = percent(stepProgress)
  return <>
    <Link className="back" to="/projects"><ArrowLeft size={17} /> All projects</Link>
    <header className="page-heading">
      <div><div className="row"><StatusBadge status={project.status} /><span className="muted">{project.category}</span></div><h1>{project.name}</h1></div>
      <button className="button" onClick={() => setEditing(true)}>Edit project</button>
    </header>
    <nav className="tabs" aria-label="Project sections">
      {['Overview', 'Steps', 'Materials', 'Resources'].map(tab =>
        <NavLink end key={tab} to={'/projects/' + id + (tab === 'Overview' ? '' : '/' + tab.toLowerCase())}>{tab}</NavLink>)}
    </nav>
    {(section === 'overview' || section === 'steps') && <section className="surface metric">
      <div className="row between"><h2>Step progress</h2><strong>{progress}%</strong></div>
      <progress aria-label="Project step progress" value={stepProgress.completed} max={stepProgress.total || 1} />
      <p>{stepProgress.completed} of {stepProgress.total} steps complete</p>
    </section>}
    {(section === 'overview' || section === 'materials') && <section className="surface metric">
      <h2>Material costs</h2>
      <dl className="line-meta totals">
        <div><dt>Estimated total</dt><dd>{cost(materialTotals.estimatedTotal)}</dd></div>
        <div><dt>Recorded actual total</dt><dd>{cost(materialTotals.actualTotal)}</dd></div>
        <div><dt>Actual minus estimated</dt><dd>{cost(difference(materialTotals.actualTotal, materialTotals.estimatedTotal))}</dd></div>
      </dl>
      <p>Actual totals include recorded costs only.</p>
    </section>}
    {section === 'overview' && <section className="surface metric">
      <h2>Project details</h2><p className="description">{project.description || 'Add a description to capture the scope of this project.'}</p>
      <dl className="line-meta"><div><dt>Created</dt><dd>{date(project.createdAt)}</dd></div><div><dt>Updated</dt><dd>{date(project.updatedAt)}</dd></div></dl>
    </section>}
    {section === 'steps' && <Steps key={id} projectId={id} queryKey={[...key, 'steps']} changed={changed} />}
    {section === 'materials' && <Materials projectId={id} queryKey={[...key, 'materials']} changed={changed} />}
    {section === 'resources' && <Links path={path + '/resource-links'} queryKey={[...key, 'links']} changed={changed} />}
    {!['overview', 'steps', 'materials', 'resources'].includes(section) && <Empty title="Section unavailable">Choose a project section above.</Empty>}
    {editing && <ProjectEditor project={project} close={() => setEditing(false)}
      changed={() => Promise.all([changed(), query.invalidateQueries({ queryKey: projectListKey })])} />}
  </>
}
