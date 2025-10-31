import { useEffect, useState } from 'react'
import { useParams } from 'react-router-dom'
import API from '../services/api'

type Task = { id: string, title: string, dueDate?: string, isCompleted: boolean }

export default function Project() {
  const { id } = useParams()
  const [tasks, setTasks] = useState<Task[]>([])
  const [title, setTitle] = useState('')
  const [due, setDue] = useState('')
  const [plan, setPlan] = useState<any[]>([])

  const load = async () => {
    const { data } = await API.get(`/projects/${id}/tasks`)
    setTasks(data)
  }

  useEffect(()=>{ load() }, [id])

  const add = async (e: React.FormEvent) => {
    e.preventDefault()
    await API.post(`/projects/${id}/tasks`, { title, dueDate: due || null })
    setTitle(''); setDue(''); load()
  }

  const toggle = async (tid: string) => { await API.post(`/projects/${id}/tasks/${tid}/toggle`); load() }
  const del = async (tid: string) => { await API.delete(`/projects/${id}/tasks/${tid}`); load() }

  const schedule = async () => {
    const { data } = await API.post(`/projects/${id}/schedule`, { tasksPerDay: 3 })
    setPlan(data.plan)
  }

  return (
    <div>
      <h3>Tasks</h3>
      <form onSubmit={add} style={{display:'grid', gap:8, maxWidth:500}}>
        <input placeholder="Task title" value={title} onChange={e=>setTitle(e.target.value)} />
        <input type="date" value={due} onChange={e=>setDue(e.target.value)} />
        <button type="submit">Add Task</button>
      </form>

      <ul style={{listStyle:'none', padding:0, marginTop:20}}>
        {tasks.map(t=>(
          <li key={t.id} style={{display:'flex', justifyContent:'space-between', padding:'8px 0', borderBottom:'1px solid #eee'}}>
            <span style={{textDecoration: t.isCompleted ? 'line-through' : 'none'}}>{t.title} {t.dueDate ? `— due ${t.dueDate.substring(0,10)}` : ''}</span>
            <span style={{display:'flex', gap:8}}>
              <button onClick={()=>toggle(t.id)}>{t.isCompleted ? 'Uncomplete' : 'Complete'}</button>
              <button onClick={()=>del(t.id)}>Delete</button>
            </span>
          </li>
        ))}
      </ul>

      <div style={{marginTop:24}}>
        <button onClick={schedule}>Smart Schedule</button>
        {plan.length>0 && (
          <div style={{marginTop:12}}>
            <h4>Plan</h4>
            <ul>
              {plan.map((d:any)=>(
                <li key={d.date}>{new Date(d.date).toDateString()}: {d.tasks.map((t:any)=>t.title).join(', ')}</li>
              ))}
            </ul>
          </div>
        )}
      </div>
    </div>
  )
}