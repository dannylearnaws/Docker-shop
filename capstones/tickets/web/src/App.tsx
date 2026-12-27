import { useEffect, useState, type FormEvent } from 'react'

type Orders = { saved: number; mailed: number; latest: string[] }

export default function App() {
  const [left, setLeft] = useState<number | null>(null)
  const [orders, setOrders] = useState<Orders | null>(null)
  const [name, setName] = useState('')
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null)

  useEffect(() => {
    async function load() {
      try {
        const [sales, done] = await Promise.all([fetch('/api/sales'), fetch('/api/orders')])
        if (sales.ok) setLeft((await sales.json()).left)
        if (done.ok) setOrders(await done.json())
      } catch { /* the next round will try again */ }
    }
    load()
    const timer = setInterval(load, 1000)
    return () => clearInterval(timer)
  }, [])

  async function buy(event: FormEvent) {
    event.preventDefault()
    const response = await fetch('/api/sales', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ customer: name }),
    })
    if (response.ok) setMessage({ ok: true, text: `Enjoy the show, ${name}!` })
    else setMessage({ ok: false, text: (await response.json().catch(() => null))?.detail ?? 'Please try again.' })
  }

  return (
    <main>
      <section className="ticket">
        <p>One night only</p>
        <h1>The Night Owls</h1>
        <div className="left"><strong>{left ?? '...'}</strong> tickets left</div>
      </section>
      <section>
        <form onSubmit={buy}>
          <label>Your name <input value={name} onChange={e => setName(e.target.value)} /></label>
          <button>Get my ticket</button>
        </form>
        <p role="status" className={message?.ok ? 'ok' : 'bad'}>{message?.text}</p>
        <div className="numbers">
          <div><strong>{orders?.saved ?? 0}</strong>orders saved</div>
          <div><strong>{orders?.mailed ?? 0}</strong>emails sent</div>
        </div>
        <p>{orders && orders.latest.length > 0 && `Latest: ${orders.latest.join(', ')}`}</p>
      </section>
    </main>
  )
}
