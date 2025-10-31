import { Link, Outlet, useNavigate } from 'react-router-dom'

export default function App() {
  const nav = useNavigate()
  const logout = () => { localStorage.removeItem('token'); nav('/login') }
  return (
    <div style={{maxWidth:900, margin:'20px auto', fontFamily:'system-ui'}}>
      <header style={{display:'flex', justifyContent:'space-between', alignItems:'center'}}>
        <h2>Mini Project Manager</h2>
        <nav style={{display:'flex', gap:12}}>
          <Link to="/">Dashboard</Link>
          <button onClick={logout}>Logout</button>
        </nav>
      </header>
      <Outlet/>
    </div>
  )
}