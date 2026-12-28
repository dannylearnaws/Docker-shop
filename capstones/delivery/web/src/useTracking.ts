import { HttpTransportType, HubConnectionBuilder } from '@microsoft/signalr'
import { useEffect, useState } from 'react'

export type Position = { orderId: string; x: number; y: number; percent: number; status: string }

export function useTracking(orderId: string) {
  const [position, setPosition] = useState<Position | null>(null)
  const [online, setOnline] = useState(false)

  useEffect(() => {
    let active = true
    const hub = new HubConnectionBuilder().withUrl('/api/tracking', { skipNegotiation: true, transport: HttpTransportType.WebSockets }).withAutomaticReconnect().build()

    async function follow() {
      const last = await hub.invoke<Position | null>('Follow', orderId)
      if (!active) return
      if (last) setPosition(last)
      setOnline(true)
    }

    hub.on('Moved', (next: Position) => { if (active) setPosition(next) })
    hub.onreconnecting(() => { if (active) setOnline(false) })
    hub.onreconnected(follow)
    const started = hub.start().then(follow).catch(() => {})

    return () => {
      active = false
      started.finally(() => hub.stop())
    }
  }, [orderId])

  return { position, online }
}
