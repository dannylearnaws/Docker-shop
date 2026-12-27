import { useEffect, useState } from 'react'

type Product = { id: number; name: string; price: number }

export default function App() {
  const [products, setProducts] = useState<Product[]>([])
  const [server, setServer] = useState('')
  const [error, setError] = useState('')

  useEffect(() => {
    async function load() {
      try {
        const [list, info] = await Promise.all([fetch('/api/products'), fetch('/api/server')])
        if (!list.ok || !info.ok) throw new Error('The API is not ready yet.')
        setProducts(await list.json())
        setServer((await info.json()).name)
      } catch (e) {
        setError(e instanceof Error ? e.message : 'Something went wrong')
      }
    }
    load()
  }, [])

  return (
    <main>
      <h1>Docker shop</h1>
      {error && <p role="alert">{error}</p>}
      <ul>{products.map(p => <li key={p.id}><b>{p.name}</b> {p.price.toFixed(2)}</li>)}</ul>
      {server && <p>Answered by container <code>{server}</code></p>}
    </main>
  )
}
