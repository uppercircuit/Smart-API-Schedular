import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import API from '../services/api'

export default function Login() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [err, setErr] = useState('')
  const nav = useNavigate()

  const submit = async (e: React.FormEvent) => {
    e.preventDefault()
    try{
      const { data } = await API.post('/auth/login', { email, password })
      localStorage.setItem('token', data.token)
      nav('/')
    } catch{
      setErr('Invalid credentials')
    }
  }

  return (
    <div style={{maxWidth:420, margin:'80px auto'}}>
      <h3>Login</h3>
      <form onSubmit={submit} style={{display:'grid', gap:8}}>
        <input placeholder="Email" value={email} onChange={e=>setEmail(e.target.value)} />
        <input placeholder="Password" type="password" value={password} onChange={e=>setPassword(e.target.value)} />
        <button type="submit">Login</button>
      </form>
      {err && <p style={{color:'red'}}>{err}</p>}
      <p>New here? <Link to="/register">Register</Link></p>
    </div>
  )
}