import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from './api'
import { Booking } from './Booking'
import { Visits } from './Visits'

const client = new QueryClient()

export default function App() {
  const [me, setMe] = useState<{ name: string; role: string } | null>(null)
  const [name, setName] = useState('')

  async function enter(role: string) {
    if (!name.trim()) return
    await api.login(name, role)
    client.clear()
    setMe({ name, role })
  }

  if (!me) {
    return (
      <main className="login">
        <h1>Sunny Clinic</h1>
        <label>Your name <input value={name} onChange={e => setName(e.target.value)} /></label>
        <button onClick={() => enter('patient')}>I'm a patient</button>
        <button className="quiet" onClick={() => enter('doctor')}>I'm a doctor</button>
      </main>
    )
  }

  return (
    <QueryClientProvider client={client}>
      <header><h1>Sunny Clinic</h1><button className="quiet" onClick={() => setMe(null)}>Bye, {me.name}</button></header>
      <main>
        {me.role === 'patient' && <Booking />}
        <Visits role={me.role} />
      </main>
    </QueryClientProvider>
  )
}
