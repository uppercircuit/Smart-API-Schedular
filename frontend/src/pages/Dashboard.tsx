import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import API from '../services/api'

type Project = { id: string, title: string, description?: string, createdAt: string }

export default function Dashboard() {
  const [projects, setProjects] = useState<Project[]>([])
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const nav = useNavigate()

  const load = async () => {
    try{
      const { data } = await API.get('/projects')
      setProjects(data)
    }catch{
      nav('/login')
    }
  }

  useEffect(()=>{ load() }, [])

  const create = async (e: React.FormEvent) => {
    e.preventDefault()
    await API.post('/projects', { title, description })
    setTitle(''); setDescription('')
    load()
  }

  const del = async (id: string) => { await API.delete(`/projects/${id}`); load() }

  return (
    <div>
      <h3>Projects</h3>
      <form onSubmit={create} style={{display:'grid', gap:8, maxWidth:500}}>
        <input placeholder="Title" value={title} onChange={e=>setTitle(e.target.value)} />
        <input placeholder="Description (optional)" value={description} onChange={e=>setDescription(e.target.value)} />
        <button type="submit">Add Project</button>
      </form>

      <ul style={{listStyle:'none', padding:0, marginTop:20}}>
        {projects.map(p=>(
          <li key={p.id} style={{padding:'8px 0', borderBottom:'1px solid #eee', display:'flex', justifyContent:'space-between'}}>
            <div>
              <Link to={`/project/${p.id}`}><strong>{p.title}</strong></Link>
              <div style={{fontSize:12, color:'#555'}}>{p.description}</div>
            </div>
            <button onClick={()=>del(p.id)}>Delete</button>
          </li>
        ))}
      </ul>
    </div>
  )
}