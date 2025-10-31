import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import API from '../services/api'

export default function Register() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [err, setErr] = useState('')
  const nav = useNavigate()

  const submit = async (e: React.FormEvent) => {
    e.preventDefault()
    try{
      await API.post('/auth/register', { email, password })
      const { data } = await API.post('/auth/login', { email, password })
      localStorage.setItem('token', data.token)
      nav('/')
    } catch{
      setErr('Failed to register')
    }
  }

  return (
    <div style={{maxWidth:420, margin:'80px auto'}}>
      <h3>Register</h3>
      <form onSubmit={submit} style={{display:'grid', gap:8}}>
        <input placeholder="Email" value={email} onChange={e=>setEmail(e.target.value)} />
        <input placeholder="Password" type="password" value={password} onChange={e=>setPassword(e.target.value)} />
        <button type="submit">Create account</button>
      </form>
      {err && <p style={{color:'red'}}>{err}</p>}
      <p>Have an account? <Link to="/login">Login</Link></p>
    </div>
  )
}