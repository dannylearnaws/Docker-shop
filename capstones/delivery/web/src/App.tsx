import { useState } from 'react'
import { Map } from './Map'
import { useTracking } from './useTracking'

function Tracking({ orderId }: { orderId: string }) {
  const { position, online } = useTracking(orderId)
  return (
    <>
      <div className="status">
        <b>Order {orderId}</b>
        <span>{online ? position?.status ?? 'waiting' : 'connecting...'}</span>
      </div>
      <progress value={position?.percent ?? 0} max="100" />
      <Map position={position} />
    </>
  )
}

export default function App() {
  const [orderId, setOrderId] = useState(() => location.hash.slice(1))

  async function order() {
    const response = await fetch('/api/orders', { method: 'POST' })
    const { id } = await response.json()
    location.hash = id
    setOrderId(id)
  }

  return (
    <main>
      <header><h1>Hungry?</h1><button onClick={order}>Order a pizza</button></header>
      {orderId && <Tracking key={orderId} orderId={orderId} />}
    </main>
  )
}
